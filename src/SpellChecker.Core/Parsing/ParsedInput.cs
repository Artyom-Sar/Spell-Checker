namespace SpellChecker.Core.Parsing;

/// <summary>The two sections of an input document, split apart but not yet spell-checked.</summary>
public sealed class ParsedInput
{
    /// <summary>Every word from the free-format dictionary section, in order of appearance.</summary>
    public IReadOnlyList<string> DictionaryWords { get; }

    /// <summary>Each text line, verbatim (whitespace intact), from the text section.</summary>
    public IReadOnlyList<string> TextLines { get; }

    public ParsedInput(IReadOnlyList<string> dictionaryWords, IReadOnlyList<string> textLines)
    {
        DictionaryWords = dictionaryWords;
        TextLines = textLines;
    }
}
