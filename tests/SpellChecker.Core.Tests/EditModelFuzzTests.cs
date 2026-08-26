using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;
using Formatter = SpellChecker.Core.Formatting.CorrectionFormatter;

namespace SpellChecker.Core.Tests;

/// <summary>
/// Validates <see cref="SpellCheckerEngine"/> against an independent brute-force oracle.
/// </summary>
/// <remarks>
/// The oracle does not share the engine's reasoning. Instead of classifying candidates by length
/// difference, it explicitly enumerates every string reachable from the query by applying one or
/// two literal edit operations, tracking the *final* position of each edited character so the
/// "both insertions or both deletions may not be of adjacent characters" restriction can be
/// applied exactly as written. It then intersects that reachable set with the dictionary. This
/// independently exercises the repeated-character cases where several distinct deletion alignments
/// produce the same string and only some of them are adjacent.
/// </remarks>
public class EditModelFuzzTests
{
    private const string Alphabet = "abc";

    [Fact]
    public void EngineMatchesBruteForceOracle_AndExercisesEveryOutcomeBranch()
    {
        // Sparse dictionaries are essential here: with a dense dictionary almost every query
        // resolves at distance 0 or 1, so the two-edit and adjacency-restriction paths would never
        // run and a green test would prove nothing. The counters below assert that each outcome
        // (including two-edit-only corrections and outright rejections) was actually reached.
        var random = new Random(Seed: 20260826);
        List<string> universe = AllWords(maxLength: 5);
        var failures = new List<string>();
        var outcomeCounts = new Dictionary<CorrectionKind, int>();

        for (int trial = 0; trial < 60; trial++)
        {
            List<string> dictionary = universe.Where(_ => random.Next(12) == 0).ToList();
            if (dictionary.Count == 0)
            {
                continue;
            }

            var engine = new SpellCheckerEngine(SpellingDictionary.Build(dictionary));
            var dictionaryOrder = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < dictionary.Count; i++)
            {
                dictionaryOrder[dictionary[i]] = i;
            }

            var dictionarySet = new HashSet<string>(dictionary, StringComparer.Ordinal);

            foreach (string query in AllWords(maxLength: 5))
            {
                string expected = ExpectedOutput(query, dictionarySet, dictionaryOrder);
                CorrectionResult result = engine.Correct(query);
                string actual = Formatter.Format(result);

                outcomeCounts[result.Kind] = outcomeCounts.GetValueOrDefault(result.Kind) + 1;

                if (expected != actual)
                {
                    failures.Add($"dict#{trial} query='{query}' expected='{expected}' actual='{actual}'");
                }
            }
        }

        Assert.True(failures.Count == 0, $"{failures.Count} mismatch(es):{Environment.NewLine}" +
            string.Join(Environment.NewLine, failures.Take(25)));

        foreach (CorrectionKind kind in Enum.GetValues<CorrectionKind>())
        {
            Assert.True(
                outcomeCounts.GetValueOrDefault(kind) > 0,
                $"Fuzz corpus never produced a {kind} outcome, so that branch went untested.");
        }
    }

    [Fact]
    public void EngineMatchesBruteForceOracle_OnTwoEditOnlyDictionaries()
    {
        // Dictionaries built exclusively from words two characters away from the probe, so every
        // decision is made by the adjacency restriction rather than by a closer one-edit match.
        var random = new Random(Seed: 4242);
        List<string> probes = AllWords(maxLength: 5).Where(_ => random.Next(3) == 0).ToList();
        int adjacencyRejections = 0;

        foreach (string probe in probes)
        {
            List<string> dictionary = AllWords(maxLength: 5)
                .Where(w => Math.Abs(w.Length - probe.Length) == 2)
                .Where(_ => random.Next(6) == 0)
                .ToList();

            if (dictionary.Count == 0)
            {
                continue;
            }

            var dictionaryOrder = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < dictionary.Count; i++)
            {
                dictionaryOrder[dictionary[i]] = i;
            }

            var engine = new SpellCheckerEngine(SpellingDictionary.Build(dictionary));
            var dictionarySet = new HashSet<string>(dictionary, StringComparer.Ordinal);

            string expected = ExpectedOutput(probe, dictionarySet, dictionaryOrder);
            CorrectionResult result = engine.Correct(probe);

            Assert.Equal(expected, Formatter.Format(result));

            // Count cases where a same-length-difference candidate existed but every alignment was
            // adjacent, so the restriction (not mere absence of candidates) drove the rejection.
            if (result.Kind == CorrectionKind.NoCorrectionFound &&
                dictionary.Any(w => IsSubsequenceIgnoringAdjacency(probe, w)))
            {
                adjacencyRejections++;
            }
        }

        Assert.True(
            adjacencyRejections > 0,
            "No case exercised a rejection caused specifically by the adjacency restriction.");
    }

    /// <summary>
    /// True when the shorter of the two strings can be reached from the longer by removing two
    /// characters at ANY positions (adjacent ones included) - i.e. a candidate that only the
    /// adjacency restriction can disqualify.
    /// </summary>
    private static bool IsSubsequenceIgnoringAdjacency(string a, string b)
    {
        (string longer, string shorter) = a.Length >= b.Length ? (a, b) : (b, a);
        if (longer.Length != shorter.Length + 2)
        {
            return false;
        }

        for (int i = 0; i < longer.Length; i++)
        {
            for (int j = i + 1; j < longer.Length; j++)
            {
                string candidate = longer.Remove(j, 1).Remove(i, 1);
                if (string.Equals(candidate, shorter, StringComparison.Ordinal))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [Fact]
    public void EngineMatchesBruteForceOracle_OnRandomizedDictionarySubsets()
    {
        var random = new Random(Seed: 20260826);
        List<string> universe = AllWords(maxLength: 4);

        for (int trial = 0; trial < 40; trial++)
        {
            List<string> dictionary = universe.Where(_ => random.Next(4) == 0).ToList();
            if (dictionary.Count == 0)
            {
                continue;
            }

            var engine = new SpellCheckerEngine(SpellingDictionary.Build(dictionary));
            var dictionaryOrder = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < dictionary.Count; i++)
            {
                dictionaryOrder[dictionary[i]] = i;
            }

            var dictionarySet = new HashSet<string>(dictionary, StringComparer.Ordinal);

            foreach (string query in AllWords(maxLength: 4))
            {
                string expected = ExpectedOutput(query, dictionarySet, dictionaryOrder);
                string actual = Formatter.Format(engine.Correct(query));
                Assert.Equal(expected, actual);
            }
        }
    }

    private static string ExpectedOutput(
        string query,
        HashSet<string> dictionarySet,
        Dictionary<string, int> dictionaryOrder)
    {
        if (dictionarySet.Contains(query))
        {
            return query;
        }

        List<string> oneEdit = Ordered(ReachableInOneEdit(query).Where(dictionarySet.Contains), dictionaryOrder);
        if (oneEdit.Count > 0)
        {
            return oneEdit.Count == 1 ? oneEdit[0] : "{" + string.Join(" ", oneEdit) + "}";
        }

        var twoEdit = Ordered(
            ReachableInTwoEdits(query).Where(dictionarySet.Contains).Where(w => w != query),
            dictionaryOrder);

        if (twoEdit.Count == 0)
        {
            return $"{{{query}?}}";
        }

        return twoEdit.Count == 1 ? twoEdit[0] : "{" + string.Join(" ", twoEdit) + "}";
    }

    private static List<string> Ordered(IEnumerable<string> words, Dictionary<string, int> order) =>
        words.Distinct(StringComparer.Ordinal).OrderBy(w => order[w]).ToList();

    /// <summary>Every string obtainable from <paramref name="word"/> by exactly one insertion or one deletion.</summary>
    private static HashSet<string> ReachableInOneEdit(string word)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < word.Length; i++)
        {
            result.Add(word.Remove(i, 1));
        }

        for (int gap = 0; gap <= word.Length; gap++)
        {
            foreach (char c in Alphabet)
            {
                result.Add(word.Insert(gap, c.ToString()));
            }
        }

        return result;
    }

    /// <summary>
    /// Every string obtainable by exactly two edits, honouring the restriction that two deletions
    /// (or two insertions) may not target adjacent characters. Adjacency is evaluated on the
    /// positions the edited characters occupy in the longer of the two strings, which is where the
    /// two same-type edits actually sit next to one another.
    /// </summary>
    private static HashSet<string> ReachableInTwoEdits(string word)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        int n = word.Length;

        // Two deletions: positions i < j in the ORIGINAL word must not be adjacent.
        for (int i = 0; i < n; i++)
        {
            for (int j = i + 2; j < n; j++)
            {
                result.Add(word.Remove(j, 1).Remove(i, 1));
            }
        }

        // Two insertions: the inserted characters must not be adjacent in the RESULT.
        for (int gap1 = 0; gap1 <= n; gap1++)
        {
            foreach (char c1 in Alphabet)
            {
                string afterFirst = word.Insert(gap1, c1.ToString());
                for (int gap2 = 0; gap2 <= afterFirst.Length; gap2++)
                {
                    foreach (char c2 in Alphabet)
                    {
                        int firstFinalPosition = gap2 <= gap1 ? gap1 + 1 : gap1;
                        if (Math.Abs(firstFinalPosition - gap2) == 1)
                        {
                            continue; // adjacent insertions are forbidden
                        }

                        result.Add(afterFirst.Insert(gap2, c2.ToString()));
                    }
                }
            }
        }

        // One deletion plus one insertion, in either order: mixed edits carry no restriction.
        for (int i = 0; i < n; i++)
        {
            string afterDelete = word.Remove(i, 1);
            for (int gap = 0; gap <= afterDelete.Length; gap++)
            {
                foreach (char c in Alphabet)
                {
                    result.Add(afterDelete.Insert(gap, c.ToString()));
                }
            }
        }

        for (int gap = 0; gap <= n; gap++)
        {
            foreach (char c in Alphabet)
            {
                string afterInsert = word.Insert(gap, c.ToString());
                for (int i = 0; i < afterInsert.Length; i++)
                {
                    result.Add(afterInsert.Remove(i, 1));
                }
            }
        }

        return result;
    }

    private static List<string> AllWords(int maxLength)
    {
        var words = new List<string> { };
        var current = new List<string> { string.Empty };

        for (int length = 1; length <= maxLength; length++)
        {
            var next = new List<string>();
            foreach (string prefix in current)
            {
                foreach (char c in Alphabet)
                {
                    next.Add(prefix + c);
                }
            }

            words.AddRange(next);
            current = next;
        }

        return words;
    }
}
