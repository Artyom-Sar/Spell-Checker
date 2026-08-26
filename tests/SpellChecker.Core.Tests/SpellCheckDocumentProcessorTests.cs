namespace SpellChecker.Core.Tests;

public class SpellCheckDocumentProcessorTests
{
    private static readonly string Nl = Environment.NewLine;

    private static string Run(string input)
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        new SpellCheckDocumentProcessor().Process(reader, writer);
        return writer.ToString();
    }

    [Fact]
    public void SpecExample_ProducesExactExpectedOutput()
    {
        const string input =
            "rain spain plain plaint pain main mainly\n" +
            "the in on fall falls his was\n" +
            "===\n" +
            "hte rame in pain fells\n" +
            "mainy oon teh lain\n" +
            "was hints pliant\n" +
            "===\n";

        string expected =
            "the {rame?} in pain falls" + Nl +
            "{main mainly} on the plain" + Nl +
            "was {hints?} plaint" + Nl;

        Assert.Equal(expected, Run(input));
    }

    [Fact]
    public void EmptyTextSection_ProducesNoOutputLines()
    {
        string output = Run("cat dog\n===\n===\n");

        Assert.Equal(string.Empty, output);
    }

    [Fact]
    public void EmptyDictionarySection_EveryWordIsUncorrectable()
    {
        string output = Run("===\nhello world\n===\n");

        Assert.Equal("{hello?} {world?}" + Nl, output);
    }

    [Fact]
    public void WhitespaceBetweenWords_IsPreservedExactly()
    {
        string output = Run("cat dog\n===\ncat   dog\tcat\n===\n");

        Assert.Equal("cat   dog\tcat" + Nl, output);
    }

    [Fact]
    public void LeadingAndTrailingWhitespaceOnTextLine_IsPreserved()
    {
        string output = Run("cat\n===\n  cat  \n===\n");

        Assert.Equal("  cat  " + Nl, output);
    }

    [Fact]
    public void BlankTextLine_IsPreservedAsBlankOutputLine()
    {
        string output = Run("cat\n===\ncat\n\ncat\n===\n");

        Assert.Equal("cat" + Nl + Nl + "cat" + Nl, output);
    }

    [Fact]
    public void OriginalCasingOfExactMatches_IsPreserved_CorrectionsUseDictionaryCasing()
    {
        string output = Run("Rain\n===\nRAIN rian\n===\n");

        // "RAIN" is an exact case-insensitive match: printed as typed. "rian" is a one-edit
        // correction (transpose-like via delete+insert): printed in dictionary casing "Rain".
        Assert.Equal("RAIN Rain" + Nl, output);
    }

    [Fact]
    public void DictionaryIsFreeFormat_WordsMaySpanMultipleLinesOrShareOneLine()
    {
        string output = Run("rain\nspain\nplain\n===\nspain\n===\n");

        Assert.Equal("spain" + Nl, output);
    }

    [Fact]
    public void MultipleOccurrencesOfSameWordInText_AreEachCorrectedIndependently()
    {
        string output = Run("main mainly\n===\nmainy mainy\n===\n");

        Assert.Equal("{main mainly} {main mainly}" + Nl, output);
    }
}
