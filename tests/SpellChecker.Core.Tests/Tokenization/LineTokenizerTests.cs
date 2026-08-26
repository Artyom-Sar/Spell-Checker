using SpellChecker.Core.Tokenization;

namespace SpellChecker.Core.Tests.Tokenization;

public class LineTokenizerTests
{
    private static (bool IsWord, string Text)[] Spans(string line) =>
        LineTokenizer.Tokenize(line)
            .Select(t => (t.IsWord, new string(t.Slice(line))))
            .ToArray();

    [Fact]
    public void Tokenize_SplitsWordsAndWhitespaceIntoAlternatingSpans()
    {
        Assert.Equal(
            new[] { (true, "the"), (false, "  "), (true, "cat"), (false, " "), (true, "sat") },
            Spans("the  cat sat"));
    }

    [Fact]
    public void Tokenize_EmptyLine_ProducesNoTokens()
    {
        Assert.Empty(LineTokenizer.Tokenize(string.Empty));
    }

    [Fact]
    public void Tokenize_WhitespaceOnlyLine_ProducesSingleNonWordToken()
    {
        Assert.Equal(new[] { (false, "   ") }, Spans("   "));
    }

    [Fact]
    public void Tokenize_LeadingAndTrailingWhitespace_IsPreserved()
    {
        Assert.Equal(new[] { (false, "  "), (true, "cat"), (false, "  ") }, Spans("  cat  "));
    }

    [Fact]
    public void Tokenize_TabsAndMixedWhitespace_ArePreservedVerbatim()
    {
        Assert.Equal(new[] { (true, "cat"), (false, "\t\t"), (true, "dog") }, Spans("cat\t\tdog"));
    }

    [Fact]
    public void Tokenize_PunctuationIsANonWordRun()
    {
        Assert.Equal(new[] { (true, "don"), (false, "'"), (true, "t") }, Spans("don't"));
    }

    [Fact]
    public void Tokenize_DigitsAreTreatedAsNonWordContent()
    {
        Assert.Equal(new[] { (true, "abc"), (false, "123"), (true, "def") }, Spans("abc123def"));
    }

    [Fact]
    public void Tokenize_OffsetsAddressTheOriginalLine()
    {
        List<WordToken> tokens = LineTokenizer.Tokenize("ab cd");

        Assert.Equal(new WordToken(true, 0, 2), tokens[0]);
        Assert.Equal(new WordToken(false, 2, 1), tokens[1]);
        Assert.Equal(new WordToken(true, 3, 2), tokens[2]);
    }

    [Fact]
    public void ExtractWords_ReturnsOnlyWordSpansInOrder()
    {
        Assert.Equal(new[] { "the", "cat", "sat" }, LineTokenizer.ExtractWords("the, cat: sat."));
    }

    [Fact]
    public void ExtractWords_MultilineFreeFormatText_ReturnsWordsFromEachLine()
    {
        Assert.Equal(new[] { "rain", "spain", "plain" }, LineTokenizer.ExtractWords("rain spain plain"));
        Assert.Equal(new[] { "the", "in", "on" }, LineTokenizer.ExtractWords("the in on"));
    }
}
