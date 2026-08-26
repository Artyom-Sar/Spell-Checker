namespace SpellChecker.Core.Tokenization;

/// <summary>
/// Splits a line into alternating word and non-word runs. A word is a maximal run of letters
/// (<see cref="char.IsLetter(char)"/>), matching the specification's definition of words as
/// "strings of letters"; everything else is a non-word run that output must reproduce exactly.
/// </summary>
public static class LineTokenizer
{
    /// <summary>Appends the tokens of <paramref name="line"/> to <paramref name="tokens"/>.</summary>
    public static void Tokenize(ReadOnlySpan<char> line, List<WordToken> tokens)
    {
        int length = line.Length;
        int i = 0;

        while (i < length)
        {
            bool isWord = char.IsLetter(line[i]);
            int start = i;

            do
            {
                i++;
            }
            while (i < length && char.IsLetter(line[i]) == isWord);

            tokens.Add(new WordToken(isWord, start, i - start));
        }
    }

    public static List<WordToken> Tokenize(string line)
    {
        var tokens = new List<WordToken>();
        Tokenize(line.AsSpan(), tokens);
        return tokens;
    }

    /// <summary>Extracts just the words from free-format text, in order of appearance.</summary>
    public static IEnumerable<string> ExtractWords(string text)
    {
        foreach (WordToken token in Tokenize(text))
        {
            if (token.IsWord)
            {
                yield return text.Substring(token.Start, token.Length);
            }
        }
    }
}
