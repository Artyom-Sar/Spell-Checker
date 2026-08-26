namespace SpellChecker.Core.Correction;

public enum CorrectionKind
{
    /// <summary>The word is in the dictionary; print it unchanged, in its original casing.</summary>
    ExactMatch,

    /// <summary>No dictionary word is within two permitted edits; print "{word?}".</summary>
    NoCorrectionFound,

    /// <summary>Exactly one dictionary word qualifies; print it, in dictionary casing.</summary>
    SingleCorrection,

    /// <summary>More than one dictionary word qualifies; print them all in dictionary order.</summary>
    MultipleCorrections,
}
