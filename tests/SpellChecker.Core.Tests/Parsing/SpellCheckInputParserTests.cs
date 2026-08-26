using SpellChecker.Core.Parsing;

namespace SpellChecker.Core.Tests.Parsing;

public class SpellCheckInputParserTests
{
    [Fact]
    public void Parse_SplitsDictionaryAndTextSectionsOnDelimiterLines()
    {
        using var reader = new StringReader("rain spain\nplain\n===\nhte rame\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Equal(new[] { "rain", "spain", "plain" }, parsed.DictionaryWords);
        Assert.Equal(new[] { "hte rame" }, parsed.TextLines);
    }

    [Fact]
    public void Parse_EmptyTextSection_ProducesNoTextLines()
    {
        using var reader = new StringReader("cat dog\n===\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Equal(new[] { "cat", "dog" }, parsed.DictionaryWords);
        Assert.Empty(parsed.TextLines);
    }

    [Fact]
    public void Parse_EmptyDictionarySection_ProducesNoDictionaryWords()
    {
        using var reader = new StringReader("===\nhello world\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Empty(parsed.DictionaryWords);
        Assert.Equal(new[] { "hello world" }, parsed.TextLines);
    }

    [Fact]
    public void Parse_BothSectionsEmpty()
    {
        using var reader = new StringReader("===\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Empty(parsed.DictionaryWords);
        Assert.Empty(parsed.TextLines);
    }

    [Fact]
    public void Parse_TextLinesPreserveBlankLinesWithinTheSection()
    {
        using var reader = new StringReader("cat\n===\nfirst\n\nsecond\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Equal(new[] { "first", "", "second" }, parsed.TextLines);
    }

    [Fact]
    public void Parse_MissingClosingDelimiter_StopsAtEndOfInputInsteadOfThrowing()
    {
        using var reader = new StringReader("cat\n===\nline one\nline two");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Equal(new[] { "line one", "line two" }, parsed.TextLines);
    }

    [Fact]
    public void Parse_DelimiterLineWithSurroundingWhitespace_IsStillRecognized()
    {
        using var reader = new StringReader("cat\n  ===  \nline\n===\n");

        var parsed = SpellCheckInputParser.Parse(reader);

        Assert.Equal(new[] { "cat" }, parsed.DictionaryWords);
        Assert.Equal(new[] { "line" }, parsed.TextLines);
    }
}
