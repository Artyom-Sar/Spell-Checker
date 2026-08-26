namespace SpellChecker.Core.Dictionary;

/// <summary>
/// An immutable, case-insensitive index over the dictionary supporting two allocation-free
/// lookups: exact match, and "which dictionary words reduce to this string when one character is
/// deleted". Each distinct word (compared case-insensitively) is stored once, in the casing and
/// relative position of its first appearance, so callers can reproduce both the required output
/// casing and the required dictionary ordering.
/// </summary>
/// <remarks>
/// <para>
/// Only a <em>single</em>-deletion index is stored. A two-deletion index would let a query find
/// dictionary words two characters longer in one lookup, but it costs O(L²) entries per word
/// rather than O(L) — measured at roughly 330 MB for 50,000 short words and around 5 GB for 20,000
/// 50-character words, which is not viable for the large dictionaries the specification warns
/// about. Instead, the engine reaches those words by probing this index with the query plus one
/// inserted letter, drawn from the alphabet actually observed in the dictionary
/// (see <see cref="Alphabet"/>). That trades a modest amount of work on the comparatively rare
/// two-edit path for an order-of-magnitude reduction in memory.
/// </para>
/// <para>
/// Posting lists are stored in a single flat <c>int[]</c> addressed by offsets (a compressed
/// sparse-row layout) rather than one <c>List&lt;T&gt;</c> object per key. Most variants are
/// produced by exactly one word, and a per-key list would cost roughly 128 bytes of object and
/// growth-slack overhead each; the flat array costs four bytes per posting.
/// </para>
/// <para>
/// <b>Thread safety:</b> instances are fully immutable once <see cref="Build"/> returns and hold
/// no lazy or memoised state, so a single instance may be shared across threads and queried
/// concurrently without synchronisation. Lookups return <see cref="ReadOnlySpan{T}"/> views over
/// internal storage, so callers cannot mutate it.
/// </para>
/// </remarks>
public sealed class SpellingDictionary
{
    private readonly string[] _words;
    private readonly string[] _lowerWords;
    private readonly Dictionary<string, int> _wordIds;
    private readonly Dictionary<string, int> _variantSlots;
    private readonly int[] _postingStarts;
    private readonly int[] _postings;
    private readonly char[] _alphabet;

    private readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> _wordIdLookup;
    private readonly Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> _variantLookup;

    private SpellingDictionary(
        string[] words,
        string[] lowerWords,
        Dictionary<string, int> wordIds,
        Dictionary<string, int> variantSlots,
        int[] postingStarts,
        int[] postings,
        char[] alphabet)
    {
        _words = words;
        _lowerWords = lowerWords;
        _wordIds = wordIds;
        _variantSlots = variantSlots;
        _postingStarts = postingStarts;
        _postings = postings;
        _alphabet = alphabet;

        _wordIdLookup = _wordIds.GetAlternateLookup<ReadOnlySpan<char>>();
        _variantLookup = _variantSlots.GetAlternateLookup<ReadOnlySpan<char>>();

        MaxWordLength = 0;
        foreach (string word in lowerWords)
        {
            if (word.Length > MaxWordLength)
            {
                MaxWordLength = word.Length;
            }
        }

        _lengthPresent = new bool[MaxWordLength + 1];
        foreach (string word in lowerWords)
        {
            _lengthPresent[word.Length] = true;
        }
    }

    private readonly bool[] _lengthPresent;

    /// <summary>
    /// True when the dictionary holds at least one word of exactly this length. Lets the engine
    /// skip an entire search branch when no candidate could possibly have the required length.
    /// </summary>
    public bool HasWordOfLength(int length) =>
        (uint)length < (uint)_lengthPresent.Length && _lengthPresent[length];

    /// <summary>Number of distinct dictionary words.</summary>
    public int Count => _words.Length;

    /// <summary>Length of the longest dictionary word.</summary>
    public int MaxWordLength { get; }

    /// <summary>The distinct letters appearing anywhere in the dictionary, lowercased.</summary>
    public ReadOnlySpan<char> Alphabet => _alphabet;

    /// <summary>The word with the given id, in its original dictionary casing.</summary>
    public string GetWord(int id) => _words[id];

    /// <summary>The word with the given id, lowercased.</summary>
    public string GetLowerWord(int id) => _lowerWords[id];

    /// <summary>
    /// Builds the index from the dictionary words in their original order. Words that repeat
    /// case-insensitively are indexed once: the first occurrence fixes both the output casing and
    /// the ordering position. Word ids are assigned in dictionary order, so ordering candidates by
    /// id reproduces dictionary order.
    /// </summary>
    public static SpellingDictionary Build(IEnumerable<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        var wordIds = new Dictionary<string, int>(StringComparer.Ordinal);
        var wordList = new List<string>();
        var lowerList = new List<string>();
        var alphabet = new HashSet<char>();

        foreach (string original in words)
        {
            string lower = original.ToLowerInvariant();
            if (!wordIds.TryAdd(lower, wordList.Count))
            {
                continue;
            }

            wordList.Add(original);
            lowerList.Add(lower);
            foreach (char c in lower)
            {
                alphabet.Add(c);
            }
        }

        var variantSlots = new Dictionary<string, int>(StringComparer.Ordinal);
        var slotLookup = variantSlots.GetAlternateLookup<ReadOnlySpan<char>>();
        var pairSlots = new List<int>();
        var pairWords = new List<int>();

        char[]? rented = null;
        Span<char> buffer = stackalloc char[StackBufferSize];
        for (int id = 0; id < lowerList.Count; id++)
        {
            string lower = lowerList[id];
            if (lower.Length == 0)
            {
                continue;
            }

            int variantLength = lower.Length - 1;
            if (variantLength > StackBufferSize && (rented is null || rented.Length < variantLength))
            {
                rented = new char[variantLength];
            }

            Span<char> variant = variantLength <= StackBufferSize
                ? buffer[..variantLength]
                : rented.AsSpan(0, variantLength);

            for (int i = 0; i < lower.Length; i++)
            {
                if (WordVariantWriter.IsRedundantDeletion(lower, i))
                {
                    continue;
                }

                WordVariantWriter.WriteWithoutOne(lower, i, variant);
                pairSlots.Add(GetOrAddSlot(variantSlots, slotLookup, variant));
                pairWords.Add(id);
            }
        }

        (int[] starts, int[] postings) = BuildPostings(variantSlots.Count, pairSlots, pairWords);

        return new SpellingDictionary(
            wordList.ToArray(),
            lowerList.ToArray(),
            wordIds,
            variantSlots,
            starts,
            postings,
            alphabet.ToArray());
    }

    /// <summary>Finds the id of an exact (already lowercased) dictionary word.</summary>
    public bool TryGetId(ReadOnlySpan<char> lowerWord, out int id) =>
        _wordIdLookup.TryGetValue(lowerWord, out id);

    /// <summary>
    /// Ids of the dictionary words that become <paramref name="variant"/> when exactly one
    /// character is deleted from them. Every returned word is one character longer than
    /// <paramref name="variant"/>, and ids are in ascending (dictionary) order.
    /// </summary>
    public ReadOnlySpan<int> GetWordsOneDeletionFrom(ReadOnlySpan<char> variant)
    {
        if (!_variantLookup.TryGetValue(variant, out int slot))
        {
            return ReadOnlySpan<int>.Empty;
        }

        int start = _postingStarts[slot];
        return _postings.AsSpan(start, _postingStarts[slot + 1] - start);
    }

    internal const int StackBufferSize = 256;

    private static int GetOrAddSlot(
        Dictionary<string, int> slots,
        Dictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> lookup,
        ReadOnlySpan<char> variant)
    {
        if (lookup.TryGetValue(variant, out int slot))
        {
            return slot;
        }

        slot = slots.Count;
        slots[new string(variant)] = slot;
        return slot;
    }

    /// <summary>
    /// Converts the (slot, word) pairs into a compressed sparse-row layout via a counting sort.
    /// Pairs are produced in ascending word-id order, and a counting sort is stable, so each
    /// slot's postings come out sorted by id — which is exactly dictionary order.
    /// </summary>
    private static (int[] Starts, int[] Postings) BuildPostings(
        int slotCount,
        List<int> pairSlots,
        List<int> pairWords)
    {
        var starts = new int[slotCount + 1];
        foreach (int slot in pairSlots)
        {
            starts[slot + 1]++;
        }

        for (int i = 1; i <= slotCount; i++)
        {
            starts[i] += starts[i - 1];
        }

        var cursors = new int[slotCount];
        starts.AsSpan(0, slotCount).CopyTo(cursors);

        var postings = new int[pairSlots.Count];
        for (int i = 0; i < pairSlots.Count; i++)
        {
            postings[cursors[pairSlots[i]]++] = pairWords[i];
        }

        return (starts, postings);
    }
}
