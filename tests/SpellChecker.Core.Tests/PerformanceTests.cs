using System.Diagnostics;
using System.Text;
using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Tests;

/// <summary>
/// Demonstrates that cost scales with dictionary size and text size, not with their product, by
/// running a large synthetic dictionary and text through the full pipeline within a generous time
/// budget. These are coarse smoke tests for scalability, not micro-benchmarks: exact timings vary
/// by machine, so the budgets below are deliberately generous to avoid flakiness on slower CI
/// hardware, while still being tight enough to catch an accidental reintroduction of an O(D * T)
/// brute-force comparison.
/// </summary>
public class PerformanceTests
{
    [Fact]
    public void LargeDictionaryAndText_CompletesWithinGenerousTimeBudget()
    {
        var random = new Random(Seed: 42);
        List<string> dictionaryWords = GenerateRandomWords(random, count: 50_000, minLength: 4, maxLength: 12);

        List<string> queryWords = new(60_000);
        queryWords.AddRange(dictionaryWords.Take(20_000)); // exact matches
        foreach (string word in dictionaryWords.Skip(20_000).Take(20_000))
        {
            queryWords.Add(MutateByOneEdit(word, random)); // near-miss corrections
        }

        queryWords.AddRange(GenerateRandomWords(random, count: 20_000, minLength: 4, maxLength: 12)); // mostly unmatched

        string input = BuildInputDocument(dictionaryWords, queryWords);

        var stopwatch = Stopwatch.StartNew();
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        new SpellCheckDocumentProcessor().Process(reader, writer);
        stopwatch.Stop();

        Assert.True(
            stopwatch.Elapsed < TimeSpan.FromSeconds(20),
            $"Processing 50,000 dictionary words and 60,000 query words took {stopwatch.Elapsed}, " +
            "which suggests non-linear (e.g. brute-force) scaling.");
        Assert.False(string.IsNullOrEmpty(writer.ToString())); // sanity: some output was produced.
    }

    [Fact]
    public void PerWordLookupCost_IsInsensitiveToDictionarySize()
    {
        // If lookups were O(dictionary size) instead of O(1)-average, a 20x larger dictionary
        // would take roughly 20x longer per lookup. We assert it does not.
        var random = new Random(Seed: 7);
        List<string> smallDictionary = GenerateRandomWords(random, count: 2_000, minLength: 4, maxLength: 12);
        List<string> largeDictionary = GenerateRandomWords(random, count: 40_000, minLength: 4, maxLength: 12);
        largeDictionary.AddRange(smallDictionary);

        var smallIndex = SpellingDictionary.Build(smallDictionary);
        var largeIndex = SpellingDictionary.Build(largeDictionary);

        List<string> probes = GenerateRandomWords(random, count: 5_000, minLength: 4, maxLength: 12);

        long smallElapsedTicks = TimeLookups(smallIndex, probes);
        long largeElapsedTicks = TimeLookups(largeIndex, probes);

        // Generous slack (5x) to absorb noise while still catching genuinely linear degradation.
        Assert.True(
            largeElapsedTicks < smallElapsedTicks * 5 + TimeSpan.FromMilliseconds(500).Ticks,
            $"Lookups against a 20x larger dictionary took {largeElapsedTicks} ticks vs " +
            $"{smallElapsedTicks} ticks for the small dictionary, suggesting lookup cost scales " +
            "with dictionary size.");
    }

    [Fact]
    public void IndexMemory_StaysWithinBudgetForAModeratelyLargeDictionary()
    {
        // Guards the deliberate choice to index only single deletions. A two-deletion index costs
        // O(L^2) entries per word instead of O(L); for this corpus that measured at well over a
        // gigabyte, versus roughly 65 MB here. The ceiling is loose enough not to be brittle but
        // far below what the O(L^2) layout would need, so a regression would trip it.
        var random = new Random(Seed: 31);
        List<string> words = GenerateRandomWords(random, count: 20_000, minLength: 20, maxLength: 30);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long before = GC.GetTotalMemory(forceFullCollection: true);

        var dictionary = SpellingDictionary.Build(words);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        long after = GC.GetTotalMemory(forceFullCollection: true);

        double megabytes = (after - before) / 1024.0 / 1024.0;
        GC.KeepAlive(dictionary);

        Assert.True(
            megabytes < 250,
            $"Dictionary index retained {megabytes:F1} MB for 20,000 words of 20-30 characters, " +
            "which suggests the per-word index grew from O(L) to O(L^2) entries.");
    }

    private static long TimeLookups(SpellingDictionary index, List<string> probes)
    {
        var engine = new SpellCheckerEngine(index);
        var stopwatch = Stopwatch.StartNew();
        foreach (string probe in probes)
        {
            engine.Correct(probe);
        }

        stopwatch.Stop();
        return stopwatch.ElapsedTicks;
    }

    private static string BuildInputDocument(List<string> dictionaryWords, List<string> queryWords)
    {
        var builder = new StringBuilder();
        builder.AppendLine(string.Join(' ', dictionaryWords));
        builder.AppendLine("===");
        builder.AppendLine(string.Join(' ', queryWords));
        builder.AppendLine("===");
        return builder.ToString();
    }

    private static List<string> GenerateRandomWords(Random random, int count, int minLength, int maxLength)
    {
        var words = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            int length = random.Next(minLength, maxLength + 1);
            var chars = new char[length];
            for (int j = 0; j < length; j++)
            {
                chars[j] = (char)('a' + random.Next(26));
            }

            words.Add(new string(chars));
        }

        return words;
    }

    private static string MutateByOneEdit(string word, Random random)
    {
        if (random.Next(2) == 0)
        {
            // Delete one character.
            int index = random.Next(word.Length);
            return word.Remove(index, 1);
        }

        // Insert one random character.
        int insertAt = random.Next(word.Length + 1);
        char letter = (char)('a' + random.Next(26));
        return word.Insert(insertAt, letter.ToString());
    }
}
