using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Correction;

/// <summary>
/// Finds corrections for a single word against a <see cref="SpellingDictionary"/>, applying the
/// specification's rules for zero, one, and two edits, where an edit is a single insertion or
/// deletion and two edits of the same type may not target adjacent characters.
/// </summary>
/// <remarks>
/// <para>
/// Because substitutions are not permitted, the difference in length between the query and a
/// candidate determines which edits could possibly connect them:
/// </para>
/// <list type="table">
/// <listheader><term>Length difference</term><description>Only possible correction</description></listheader>
/// <item><term>0</term><description>identical (no edits), or one deletion plus one insertion; never a single edit</description></item>
/// <item><term>1</term><description>a single deletion or insertion</description></item>
/// <item><term>2</term><description>two deletions or two insertions, subject to the adjacency restriction</description></item>
/// <item><term>&gt; 2</term><description>unreachable within two edits</description></item>
/// </list>
/// <para>
/// This follows from the identity <c>distance(A, B) = |A| + |B| - 2 · LCS(A, B)</c> for
/// insert/delete-only edit distance. Equal-length pairs therefore always pair a deletion with an
/// insertion, which is a mixed pair, and the adjacency restriction — which applies only when both
/// edits are insertions or both are deletions — never constrains them.
/// </para>
/// <para>
/// <b>Thread safety:</b> the engine holds no mutable state beyond the immutable dictionary, and
/// every buffer it uses is local to a call, so one instance may be used concurrently from multiple
/// threads.
/// </para>
/// </remarks>
public sealed class SpellCheckerEngine
{
    private readonly SpellingDictionary _dictionary;

    public SpellCheckerEngine(SpellingDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        _dictionary = dictionary;
    }

    public CorrectionResult Correct(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return Correct(word.AsSpan(), word);
    }

    /// <summary>
    /// True when <paramref name="word"/> is in the dictionary (compared case-insensitively).
    /// Lets a caller handle the common case of a correctly spelled word — which is echoed back
    /// unchanged — without materialising a string for it.
    /// </summary>
    public bool IsInDictionary(ReadOnlySpan<char> word)
    {
        Span<char> buffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> lower = AllocateVariant(buffer, word.Length);
        word.ToLowerInvariant(lower);
        return _dictionary.TryGetId(lower, out _);
    }

    /// <summary>
    /// Corrects <paramref name="word"/>, using <paramref name="originalText"/> as the text echoed
    /// back for exact matches and unmatched words.
    /// </summary>
    public CorrectionResult Correct(ReadOnlySpan<char> word, string originalText)
    {
        int length = word.Length;
        Span<char> lowerBuffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> lower = length <= SpellingDictionary.StackBufferSize
            ? lowerBuffer[..length]
            : new char[length];

        word.ToLowerInvariant(lower);

        if (_dictionary.TryGetId(lower, out _))
        {
            return CorrectionResult.ExactMatch(originalText);
        }

        var candidates = new List<int>();

        CollectOneEditCandidates(lower, candidates);
        if (candidates.Count == 0)
        {
            CollectTwoEditCandidates(lower, candidates);
        }

        return candidates.Count == 0
            ? CorrectionResult.NoCorrection(originalText)
            : CorrectionResult.Corrected(originalText, ToOrderedWords(candidates));
    }

    private void CollectOneEditCandidates(ReadOnlySpan<char> word, List<int> candidates)
    {
        // Dictionary word one character longer: deleting one of its characters yields the query.
        if (_dictionary.HasWordOfLength(word.Length + 1))
        {
            foreach (int id in _dictionary.GetWordsOneDeletionFrom(word))
            {
                candidates.Add(id);
            }
        }

        if (word.Length == 0 || !_dictionary.HasWordOfLength(word.Length - 1))
        {
            return;
        }

        // Dictionary word one character shorter: deleting one character from the query yields it.
        Span<char> variantBuffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> variant = AllocateVariant(variantBuffer, word.Length - 1);

        for (int i = 0; i < word.Length; i++)
        {
            if (WordVariantWriter.IsRedundantDeletion(word, i))
            {
                continue;
            }

            WordVariantWriter.WriteWithoutOne(word, i, variant);
            if (_dictionary.TryGetId(variant, out int id))
            {
                candidates.Add(id);
            }
        }
    }

    private void CollectTwoEditCandidates(ReadOnlySpan<char> word, List<int> candidates)
    {
        // Each branch targets candidates of one specific length; skip any length the dictionary
        // does not contain at all rather than probing the index for it.
        if (_dictionary.HasWordOfLength(word.Length))
        {
            CollectEqualLengthCandidates(word, candidates);
        }

        if (_dictionary.HasWordOfLength(word.Length - 2))
        {
            CollectShorterByTwoCandidates(word, candidates);
        }

        if (_dictionary.HasWordOfLength(word.Length + 2))
        {
            CollectLongerByTwoCandidates(word, candidates);
        }
    }

    /// <summary>
    /// Dictionary words of the same length, reached by one deletion plus one insertion. Deleting
    /// one character from the query and from the candidate must land on the same string, so the
    /// query's own single-deletion variants are exactly the right probes. Mixed edits are never
    /// restricted, so no adjacency check applies.
    /// </summary>
    private void CollectEqualLengthCandidates(ReadOnlySpan<char> word, List<int> candidates)
    {
        if (word.Length == 0)
        {
            return;
        }

        Span<char> variantBuffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> variant = AllocateVariant(variantBuffer, word.Length - 1);

        for (int i = 0; i < word.Length; i++)
        {
            if (WordVariantWriter.IsRedundantDeletion(word, i))
            {
                continue;
            }

            WordVariantWriter.WriteWithoutOne(word, i, variant);
            foreach (int id in _dictionary.GetWordsOneDeletionFrom(variant))
            {
                candidates.Add(id);
            }
        }
    }

    /// <summary>
    /// Dictionary words two characters shorter, reached by deleting two characters from the query.
    /// Both edits are deletions, so each candidate must clear the adjacency restriction.
    /// </summary>
    private void CollectShorterByTwoCandidates(ReadOnlySpan<char> word, List<int> candidates)
    {
        if (word.Length < 2)
        {
            return;
        }

        Span<char> variantBuffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> variant = AllocateVariant(variantBuffer, word.Length - 2);

        for (int first = 0; first < word.Length; first++)
        {
            if (WordVariantWriter.IsRedundantDeletion(word, first))
            {
                continue;
            }

            for (int second = first + 1; second < word.Length; second++)
            {
                if (WordVariantWriter.IsRedundantSecondDeletion(word, first, second))
                {
                    continue;
                }

                WordVariantWriter.WriteWithoutTwo(word, first, second, variant);
                if (_dictionary.TryGetId(variant, out int id) &&
                    DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters(word, variant))
                {
                    candidates.Add(id);
                }
            }
        }
    }

    /// <summary>
    /// Dictionary words two characters longer, reached by inserting two characters into the query.
    /// </summary>
    /// <remarks>
    /// Rather than store a two-deletion index — which costs O(L²) entries per dictionary word and
    /// dominates memory — this inserts one letter into the query and asks the single-deletion index
    /// which words are one further deletion away. Any word two characters longer than the query
    /// must pass through such an intermediate string. Only letters that actually occur in the
    /// dictionary are tried, since inserting any other letter cannot produce a dictionary word.
    /// Both edits are insertions, so each candidate must clear the adjacency restriction.
    /// </remarks>
    private void CollectLongerByTwoCandidates(ReadOnlySpan<char> word, List<int> candidates)
    {
        ReadOnlySpan<char> alphabet = _dictionary.Alphabet;
        int intermediateLength = word.Length + 1;

        Span<char> intermediateBuffer = stackalloc char[SpellingDictionary.StackBufferSize];
        Span<char> intermediate = AllocateVariant(intermediateBuffer, intermediateLength);

        foreach (char letter in alphabet)
        {
            for (int gap = 0; gap <= word.Length; gap++)
            {
                if (WordVariantWriter.IsRedundantInsertion(word, gap, letter))
                {
                    continue;
                }

                WordVariantWriter.WriteWithInsertion(word, gap, letter, intermediate);
                foreach (int id in _dictionary.GetWordsOneDeletionFrom(intermediate))
                {
                    if (DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters(
                            _dictionary.GetLowerWord(id), word))
                    {
                        candidates.Add(id);
                    }
                }
            }
        }
    }

    private static Span<char> AllocateVariant(Span<char> buffer, int length) =>
        length <= buffer.Length ? buffer[..length] : new char[length];

    /// <summary>
    /// Sorts candidate ids ascending and removes duplicates. Ids are assigned in dictionary order,
    /// so this yields the corrections in the order the words appear in the dictionary.
    /// </summary>
    private List<string> ToOrderedWords(List<int> candidates)
    {
        if (candidates.Count == 1)
        {
            return new List<string>(1) { _dictionary.GetWord(candidates[0]) };
        }

        candidates.Sort();

        var words = new List<string>();
        int previous = -1;
        foreach (int id in candidates)
        {
            if (id != previous)
            {
                words.Add(_dictionary.GetWord(id));
                previous = id;
            }
        }

        return words;
    }
}
