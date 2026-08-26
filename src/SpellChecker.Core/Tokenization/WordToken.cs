namespace SpellChecker.Core.Tokenization;

/// <summary>
/// A contiguous span of a line: either a word (a maximal run of letters) or a non-word run
/// (whitespace and punctuation) that must be reproduced verbatim.
/// </summary>
/// <remarks>
/// Tokens carry offsets into the source line rather than substrings, so tokenizing a line
/// allocates nothing. Callers slice the original line with <see cref="Slice"/>.
/// </remarks>
public readonly record struct WordToken(bool IsWord, int Start, int Length)
{
    public ReadOnlySpan<char> Slice(ReadOnlySpan<char> line) => line.Slice(Start, Length);
}
