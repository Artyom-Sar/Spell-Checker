using SpellChecker.Core.Correction;
using SpellChecker.Core.Formatting;

namespace SpellChecker.Core.Tests.Formatting;

public class CorrectionFormatterTests
{
    [Fact]
    public void ExactMatch_FormatsAsTheOriginalWord()
    {
        var result = CorrectionResult.ExactMatch("Was");

        Assert.Equal("Was", CorrectionFormatter.Format(result));
    }

    [Fact]
    public void NoCorrection_FormatsWithQuestionMarkInsideBraces()
    {
        var result = CorrectionResult.NoCorrection("rame");

        Assert.Equal("{rame?}", CorrectionFormatter.Format(result));
    }

    [Fact]
    public void SingleCorrection_FormatsAsBareWord_NoBraces()
    {
        var result = CorrectionResult.Corrected("fells", new[] { "falls" });

        Assert.Equal("falls", CorrectionFormatter.Format(result));
    }

    [Fact]
    public void MultipleCorrections_FormatsAsBraceEnclosedSpaceSeparatedList()
    {
        var result = CorrectionResult.Corrected("mainy", new[] { "main", "mainly" });

        Assert.Equal("{main mainly}", CorrectionFormatter.Format(result));
    }
}
