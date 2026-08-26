using SpellChecker.Core.Correction;

namespace SpellChecker.Core.Formatting;

/// <summary>Renders a <see cref="CorrectionResult"/> as the output text the spec requires.</summary>
public static class CorrectionFormatter
{
    public static string Format(CorrectionResult result) => result.Kind switch
    {
        CorrectionKind.ExactMatch => result.OriginalWord,
        CorrectionKind.NoCorrectionFound => $"{{{result.OriginalWord}?}}",
        CorrectionKind.SingleCorrection => result.Corrections[0],
        CorrectionKind.MultipleCorrections => "{" + string.Join(" ", result.Corrections) + "}",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Kind, "Unknown correction kind."),
    };
}
