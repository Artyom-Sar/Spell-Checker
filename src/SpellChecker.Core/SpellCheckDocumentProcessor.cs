using System.Text;
using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;
using SpellChecker.Core.Formatting;
using SpellChecker.Core.Parsing;
using SpellChecker.Core.Tokenization;

namespace SpellChecker.Core;

/// <summary>
/// Runs the full pipeline: parse the input document, index the dictionary, correct every word of
/// every text line, and write the results out with whitespace preserved.
/// </summary>
public sealed class SpellCheckDocumentProcessor
{
    public void Process(TextReader input, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);

        ParsedInput parsed = SpellCheckInputParser.Parse(input);
        SpellingDictionary dictionary = SpellingDictionary.Build(parsed.DictionaryWords);
        var engine = new SpellCheckerEngine(dictionary);

        var tokens = new List<WordToken>();
        var builder = new StringBuilder();

        foreach (string line in parsed.TextLines)
        {
            tokens.Clear();
            builder.Clear();
            LineTokenizer.Tokenize(line.AsSpan(), tokens);

            foreach (WordToken token in tokens)
            {
                ReadOnlySpan<char> text = token.Slice(line);

                if (!token.IsWord)
                {
                    builder.Append(text);
                }
                else if (engine.IsInDictionary(text))
                {
                    // Correctly spelled words are echoed verbatim, so no string is needed.
                    builder.Append(text);
                }
                else
                {
                    string word = line.Substring(token.Start, token.Length);
                    builder.Append(CorrectionFormatter.Format(engine.Correct(word)));
                }
            }

            output.WriteLine(builder.ToString());
        }
    }
}
