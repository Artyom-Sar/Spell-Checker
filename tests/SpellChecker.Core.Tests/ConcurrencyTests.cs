using System.Collections.Concurrent;
using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Tests;

/// <summary>
/// The dictionary index and the engine are documented as safe to share across threads once built.
/// These tests exercise that claim rather than leaving it as an unverified comment.
/// </summary>
public class ConcurrencyTests
{
    [Fact]
    public void SharedDictionaryAndEngine_ProduceIdenticalResultsUnderParallelQueries()
    {
        var random = new Random(Seed: 99);
        List<string> words = GenerateWords(random, 5_000);
        var dictionary = SpellingDictionary.Build(words);
        var engine = new SpellCheckerEngine(dictionary);

        List<string> probes = GenerateWords(random, 4_000);
        probes.AddRange(words.Take(2_000));

        // Baseline computed single-threaded.
        Dictionary<string, string> expected = probes
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(p => p, p => Describe(engine.Correct(p)), StringComparer.Ordinal);

        var mismatches = new ConcurrentBag<string>();

        Parallel.ForEach(
            Enumerable.Range(0, 8),
            new ParallelOptions { MaxDegreeOfParallelism = 8 },
            _ =>
            {
                foreach (string probe in probes)
                {
                    string actual = Describe(engine.Correct(probe));
                    if (!string.Equals(expected[probe], actual, StringComparison.Ordinal))
                    {
                        mismatches.Add($"'{probe}': expected '{expected[probe]}', got '{actual}'");
                    }
                }
            });

        Assert.True(mismatches.IsEmpty, string.Join(Environment.NewLine, mismatches.Take(10)));
    }

    [Fact]
    public void SeparateEnginesOverOneDictionary_AreAlsoSafeToRunConcurrently()
    {
        var random = new Random(Seed: 1234);
        var dictionary = SpellingDictionary.Build(GenerateWords(random, 2_000));
        List<string> probes = GenerateWords(random, 2_000);

        string[] baseline = probes
            .Select(p => Describe(new SpellCheckerEngine(dictionary).Correct(p)))
            .ToArray();

        var results = new string[8][];
        Parallel.For(0, 8, t =>
        {
            var engine = new SpellCheckerEngine(dictionary);
            results[t] = probes.Select(p => Describe(engine.Correct(p))).ToArray();
        });

        foreach (string[] run in results)
        {
            Assert.Equal(baseline, run);
        }
    }

    private static string Describe(CorrectionResult result) =>
        $"{result.Kind}:{string.Join(",", result.Corrections)}";

    private static List<string> GenerateWords(Random random, int count)
    {
        var words = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            int length = random.Next(3, 10);
            var chars = new char[length];
            for (int j = 0; j < length; j++)
            {
                chars[j] = (char)('a' + random.Next(8));
            }

            words.Add(new string(chars));
        }

        return words;
    }
}
