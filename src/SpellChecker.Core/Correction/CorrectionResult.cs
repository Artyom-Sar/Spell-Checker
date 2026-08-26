namespace SpellChecker.Core.Correction;

/// <summary>The outcome of spell-checking a single input word.</summary>
public sealed class CorrectionResult
{
    public CorrectionKind Kind { get; }

    /// <summary>The word exactly as it appeared in the input text.</summary>
    public string OriginalWord { get; }

    /// <summary>
    /// The correction candidates, in dictionary order, in their dictionary casing. Empty for
    /// <see cref="CorrectionKind.ExactMatch"/> and <see cref="CorrectionKind.NoCorrectionFound"/>.
    /// </summary>
    public IReadOnlyList<string> Corrections { get; }

    private CorrectionResult(CorrectionKind kind, string originalWord, IReadOnlyList<string> corrections)
    {
        Kind = kind;
        OriginalWord = originalWord;
        Corrections = corrections;
    }

    public static CorrectionResult ExactMatch(string originalWord) =>
        new(CorrectionKind.ExactMatch, originalWord, Array.Empty<string>());

    public static CorrectionResult NoCorrection(string originalWord) =>
        new(CorrectionKind.NoCorrectionFound, originalWord, Array.Empty<string>());

    /// <summary>Builds a single/multiple-correction result; <paramref name="corrections"/> must be non-empty.</summary>
    public static CorrectionResult Corrected(string originalWord, IReadOnlyList<string> corrections)
    {
        if (corrections.Count == 0)
        {
            throw new ArgumentException("A corrected result requires at least one candidate.", nameof(corrections));
        }

        var kind = corrections.Count == 1 ? CorrectionKind.SingleCorrection : CorrectionKind.MultipleCorrections;
        return new CorrectionResult(kind, originalWord, corrections);
    }
}
