namespace SpellChecker.Core.Dictionary;

/// <summary>
/// Writes the single-character variants of a word (one deletion, two deletions, one insertion)
/// into a caller-supplied buffer.
/// </summary>
/// <remarks>
/// Every method writes into a <see cref="Span{T}"/> the caller owns, so query-time variant
/// enumeration allocates nothing. The <c>Distinct*</c> helpers additionally skip index choices
/// that are guaranteed to reproduce a variant an earlier index already produced, which matters for
/// words containing runs of repeated letters.
/// </remarks>
public static class WordVariantWriter
{
    /// <summary>Writes <paramref name="word"/> with the character at <paramref name="index"/> removed.</summary>
    public static void WriteWithoutOne(ReadOnlySpan<char> word, int index, Span<char> destination)
    {
        word[..index].CopyTo(destination);
        word[(index + 1)..].CopyTo(destination[index..]);
    }

    /// <summary>Writes <paramref name="word"/> with the characters at <paramref name="first"/> and <paramref name="second"/> removed.</summary>
    public static void WriteWithoutTwo(ReadOnlySpan<char> word, int first, int second, Span<char> destination)
    {
        word[..first].CopyTo(destination);
        word[(first + 1)..second].CopyTo(destination[first..]);
        word[(second + 1)..].CopyTo(destination[(second - 1)..]);
    }

    /// <summary>Writes <paramref name="word"/> with <paramref name="letter"/> inserted at <paramref name="gap"/>.</summary>
    public static void WriteWithInsertion(ReadOnlySpan<char> word, int gap, char letter, Span<char> destination)
    {
        word[..gap].CopyTo(destination);
        destination[gap] = letter;
        word[gap..].CopyTo(destination[(gap + 1)..]);
    }

    /// <summary>
    /// True when deleting <paramref name="index"/> yields a string that deleting some smaller index
    /// already yielded. Deleting position i and position i-1 give the same result exactly when the
    /// two characters are equal, so only the first index of each run of equal characters is needed.
    /// </summary>
    public static bool IsRedundantDeletion(ReadOnlySpan<char> word, int index) =>
        index > 0 && word[index] == word[index - 1];

    /// <summary>
    /// As <see cref="IsRedundantDeletion"/>, for the second of two deletions. The guard
    /// <c>second &gt; first + 1</c> keeps the comparison away from the already-removed character.
    /// </summary>
    public static bool IsRedundantSecondDeletion(ReadOnlySpan<char> word, int first, int second) =>
        second > first + 1 && word[second] == word[second - 1];

    /// <summary>
    /// True when inserting <paramref name="letter"/> at <paramref name="gap"/> reproduces the string
    /// produced by inserting it at an earlier gap, which happens when the preceding character is
    /// the same letter.
    /// </summary>
    public static bool IsRedundantInsertion(ReadOnlySpan<char> word, int gap, char letter) =>
        gap > 0 && word[gap - 1] == letter;
}
