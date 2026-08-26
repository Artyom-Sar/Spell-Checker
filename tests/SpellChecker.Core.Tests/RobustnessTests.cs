using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Tests;

/// <summary>
/// Malformed or extreme input that the specification does not describe but a production component
/// must survive: absent delimiters, oversized words, and degenerate dictionaries.
/// </summary>
public class RobustnessTests
{
    private static string Run(string input)
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        new SpellCheckDocumentProcessor().Process(reader, writer);
        return writer.ToString();
    }

    [Fact]
    public void InputWithNoDelimiterAtAll_TreatsEverythingAsDictionaryAndEmitsNothing()
    {
        Assert.Equal(string.Empty, Run("just some words with no delimiter"));
    }

    [Fact]
    public void InputWithOnlyTheFirstDelimiter_StillProcessesTheTextSection()
    {
        Assert.Equal("cat" + Environment.NewLine, Run("cat\n===\ncat"));
    }

    [Fact]
    public void CompletelyEmptyInput_ProducesNoOutput()
    {
        Assert.Equal(string.Empty, Run(string.Empty));
    }

    [Fact]
    public void TrailingContentAfterSecondDelimiter_IsIgnored()
    {
        Assert.Equal("cat" + Environment.NewLine, Run("cat\n===\ncat\n===\nignored text\n"));
    }

    [Theory]
    [InlineData(50)]   // the specification's stated maximum
    [InlineData(255)]  // just under the stack buffer
    [InlineData(256)]  // exactly the stack buffer
    [InlineData(257)]  // forces the heap fallback path
    [InlineData(1000)] // far beyond the buffer
    public void WordsAtAndBeyondTheStackBufferBoundary_AreHandledCorrectly(int length)
    {
        string word = new('a', length);
        var engine = new SpellCheckerEngine(SpellingDictionary.Build(new[] { word }));

        Assert.Equal(CorrectionKind.ExactMatch, engine.Correct(word).Kind);

        // One character short: a single-deletion correction back to the dictionary word.
        var shorter = engine.Correct(new string('a', length - 1));
        Assert.Equal(CorrectionKind.SingleCorrection, shorter.Kind);
        Assert.Equal(word, shorter.Corrections[0]);

        // Two characters short: a two-deletion correction, valid because a run of identical
        // characters always admits a non-adjacent alignment.
        var muchShorter = engine.Correct(new string('a', length - 2));
        Assert.Equal(CorrectionKind.SingleCorrection, muchShorter.Kind);
    }

    [Fact]
    public void OversizedWordsFlowThroughTheWholePipeline()
    {
        string word = new('b', 400);
        string output = Run($"{word}\n===\n{word}\n===\n");

        Assert.Equal(word + Environment.NewLine, output);
    }

    [Fact]
    public void SingleLetterDictionaryAndAlphabet_BehavesSensibly()
    {
        var engine = new SpellCheckerEngine(SpellingDictionary.Build(new[] { "aaa" }));

        Assert.Equal(CorrectionKind.SingleCorrection, engine.Correct("a").Kind);
        Assert.Equal(CorrectionKind.NoCorrectionFound, engine.Correct("zzzzzz").Kind);
    }

    [Fact]
    public void QueryLongerThanEveryDictionaryWordByMoreThanTwo_FindsNothing()
    {
        var engine = new SpellCheckerEngine(SpellingDictionary.Build(new[] { "ab" }));

        Assert.Equal(CorrectionKind.NoCorrectionFound, engine.Correct("abcdefgh").Kind);
    }

    [Fact]
    public void EmptyDictionary_NeverMatchesAnything()
    {
        var engine = new SpellCheckerEngine(SpellingDictionary.Build(Array.Empty<string>()));

        Assert.Equal(CorrectionKind.NoCorrectionFound, engine.Correct("anything").Kind);
    }

    [Fact]
    public void CorrectedResult_RejectsAnEmptyCandidateList()
    {
        Assert.Throws<ArgumentException>(() => CorrectionResult.Corrected("w", Array.Empty<string>()));
    }

    [Fact]
    public void NullArguments_AreRejectedAtTheBoundary()
    {
        Assert.Throws<ArgumentNullException>(() => SpellingDictionary.Build(null!));

        var engine = new SpellCheckerEngine(SpellingDictionary.Build(new[] { "a" }));
        Assert.Throws<ArgumentNullException>(() => engine.Correct((string)null!));
        Assert.Throws<ArgumentNullException>(() => new SpellCheckerEngine(null!));
    }

    [Fact]
    public void MixedCaseIsNormalisedConsistentlyAcrossDictionaryAndText()
    {
        // The dictionary casing wins for corrections; the text casing wins for exact matches.
        string output = Run("MaIn MAINLY\n===\nmainy MaIn mainly\n===\n");

        Assert.Equal("{MaIn MAINLY} MaIn mainly" + Environment.NewLine, output);
    }
}
