using SpellChecker.Core.Tokenization;

namespace SpellChecker.Core.Parsing;

/// <summary>
/// Splits the raw input into a dictionary section and a text section, each terminated by a line
/// containing just "===". The dictionary section is free-format (only the words in it matter);
/// the text section is line-oriented and every line is kept verbatim for later formatting.
/// </summary>
public static class SpellCheckInputParser
{
    private const string SectionDelimiter = "===";

    /// <summary>
    /// Parses <paramref name="reader"/>. Tolerates a missing closing delimiter (end of input is
    /// treated as an implicit section end) rather than throwing, since the two sections are
    /// otherwise unambiguous from content alone.
    /// </summary>
    public static ParsedInput Parse(TextReader reader)
    {
        var dictionaryWords = new List<string>();
        var textLines = new List<string>();
        string? line;

        while ((line = reader.ReadLine()) != null && !IsDelimiter(line))
        {
            dictionaryWords.AddRange(LineTokenizer.ExtractWords(line));
        }

        while ((line = reader.ReadLine()) != null && !IsDelimiter(line))
        {
            textLines.Add(line);
        }

        return new ParsedInput(dictionaryWords, textLines);
    }

    private static bool IsDelimiter(string line) => line.Trim() == SectionDelimiter;
}
