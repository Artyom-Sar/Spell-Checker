using SpellChecker.Core.Correction;
using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Tests.Correction;

public class SpellCheckerEngineTests
{
    private static SpellCheckerEngine EngineFor(params string[] dictionaryWords) =>
        new(SpellingDictionary.Build(dictionaryWords));

    [Fact]
    public void ExactMatch_PrintsOriginalInputCasing_NotDictionaryCasing()
    {
        var engine = EngineFor("Rain");

        var result = engine.Correct("RAIN");

        Assert.Equal(CorrectionKind.ExactMatch, result.Kind);
        Assert.Equal("RAIN", result.OriginalWord);
    }

    [Fact]
    public void NoCorrectionFound_WhenNothingWithinTwoEdits()
    {
        var engine = EngineFor("rain", "spain", "plain");

        var result = engine.Correct("xyz");

        Assert.Equal(CorrectionKind.NoCorrectionFound, result.Kind);
        Assert.Equal("xyz", result.OriginalWord);
    }

    [Theory]
    [InlineData("hte", "the")] // same length, mixed delete+insert
    [InlineData("teh", "the")] // same length, mixed delete+insert
    public void OneOrTwoEditCorrection_SameLength_FindsSingleCandidate(string input, string expected)
    {
        var engine = EngineFor("the", "his", "was");

        var result = engine.Correct(input);

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal(expected, result.Corrections[0]);
    }

    [Fact]
    public void OneEditCorrection_DictionaryWordIsOneCharacterShorter()
    {
        // "mainy" -> "main" by deleting the trailing 'y'.
        var engine = EngineFor("main");

        var result = engine.Correct("mainy");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("main", result.Corrections[0]);
    }

    [Fact]
    public void OneEditCorrection_DictionaryWordIsOneCharacterLonger()
    {
        // "oon" -> "on" by deleting one of the 'o's.
        var engine = EngineFor("on");

        var result = engine.Correct("oon");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("on", result.Corrections[0]);
    }

    [Fact]
    public void TwoEditCorrection_DictionaryWordTwoCharactersShorter_NonAdjacentPositionsAccepted()
    {
        var engine = EngineFor("ace");

        // "abcde" -> "ace" removes 'b'(1) and 'd'(3): non-adjacent, valid.
        var result = engine.Correct("abcde");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("ace", result.Corrections[0]);
    }

    [Fact]
    public void TwoEditCorrection_DictionaryWordTwoCharactersLonger_NonAdjacentPositionsAccepted()
    {
        var engine = EngineFor("abcde");

        // "ace" -> "abcde" inserts 'b' and 'd': non-adjacent positions in the longer word, valid.
        var result = engine.Correct("ace");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("abcde", result.Corrections[0]);
    }

    [Fact]
    public void AdjacencyRestriction_RejectsCorrectionWhenOnlyAlignmentIsAdjacent()
    {
        // This is the spec's own example: "hints" -> "his" needs deleting 'n' and 't', which are
        // adjacent, and no other alignment exists (each of h,i,s appears once in "hints").
        var engine = EngineFor("his");

        var result = engine.Correct("hints");

        Assert.Equal(CorrectionKind.NoCorrectionFound, result.Kind);
    }

    [Fact]
    public void AdjacencyRestriction_RejectsCorrectionWhenDictionaryWordIsTheLongerOne()
    {
        // Same underlying pair as the spec's example, but with the roles swapped: the dictionary
        // word is now the longer one, exercising the two-deletions-from-the-dictionary-word branch.
        var engine = EngineFor("hints");

        var result = engine.Correct("his");

        Assert.Equal(CorrectionKind.NoCorrectionFound, result.Kind);
    }

    [Fact]
    public void AdjacencyRestriction_AcceptsWhenAlternateNonAdjacentAlignmentExists()
    {
        // "aabc" -> "ac" can remove (a@1, b@2) [adjacent, invalid] or (a@0, b@2) [non-adjacent,
        // valid]. Existence of the valid alignment is enough.
        var engine = EngineFor("aabc");

        var result = engine.Correct("ac");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("aabc", result.Corrections[0]);
    }

    [Fact]
    public void MultipleCorrections_AreOrderedByDictionaryAppearance_NotAlphabetically()
    {
        // Both "pain" (1 edit: delete 'y') and "mainly" (1 edit: insert 'l' before... ) are valid;
        // dictionary order places "main" before "mainly".
        var engine = EngineFor("pain", "main", "mainly", "the");

        var result = engine.Correct("mainy");

        Assert.Equal(CorrectionKind.MultipleCorrections, result.Kind);
        Assert.Equal(new[] { "main", "mainly" }, result.Corrections);
    }

    [Fact]
    public void OneEditCandidates_SuppressTwoEditCandidates_EvenIfTwoEditMatchesExist()
    {
        // "cot" is a 1-edit match for "cats" (delete 's', insert... ) -- construct explicitly:
        // dictionary has "cat" (1 edit from "cats": delete 's') and "carts" (2 edits from "cats":
        // same length would be needed for 2-edit, so use a genuine 2-edit same-length word "cots").
        var engine = EngineFor("cat", "cots");

        // "cats": deleting 's' -> "cat" (1 edit). "cots" is also within 2 edits of "cats" (same
        // length, LCS = cts = 3 = n-1) but must be suppressed because a 1-edit match exists.
        var result = engine.Correct("cats");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("cat", result.Corrections[0]);
    }

    [Fact]
    public void CaseInsensitiveMatching_WithMixedCaseDictionaryAndInput()
    {
        // "MAINY" matches both "Main" (delete 'y') and "Mainly" (insert 'l'), regardless of the
        // casing used in either the dictionary or the input.
        var engine = EngineFor("Pain", "Main", "Mainly");

        var result = engine.Correct("MAINY");

        Assert.Equal(CorrectionKind.MultipleCorrections, result.Kind);
        Assert.Equal(new[] { "Main", "Mainly" }, result.Corrections);
    }

    [Fact]
    public void BoundaryCase_SingleCharacterInputAndDictionaryWord_ExactMatch()
    {
        var engine = EngineFor("a");

        var result = engine.Correct("A");

        Assert.Equal(CorrectionKind.ExactMatch, result.Kind);
    }

    [Fact]
    public void BoundaryCase_SingleCharacterInput_OneEditToEmptyEquivalentDictionaryWord()
    {
        // A single-character dictionary word "a" is one deletion away from any two-character
        // word "ax" that starts or ends with 'a'... use the simplest possible pair instead:
        // dictionary "ab", input "a" is one deletion (delete 'b') away.
        var engine = EngineFor("ab");

        var result = engine.Correct("a");

        Assert.Equal(CorrectionKind.SingleCorrection, result.Kind);
        Assert.Equal("ab", result.Corrections[0]);
    }

    [Fact]
    public void BoundaryCase_MaxLengthFiftyCharacterWords_ExactAndCorrected()
    {
        string fifty = new string('a', 50);
        string fortyNine = new string('a', 49); // one deletion away

        var engine = EngineFor(fifty);

        Assert.Equal(CorrectionKind.ExactMatch, engine.Correct(fifty).Kind);

        var corrected = engine.Correct(fortyNine);
        Assert.Equal(CorrectionKind.SingleCorrection, corrected.Kind);
        Assert.Equal(fifty, corrected.Corrections[0]);
    }

    [Fact]
    public void LengthDifferenceGreaterThanTwo_NeverMatches()
    {
        var engine = EngineFor("a");

        var result = engine.Correct("abcd"); // length differs by 3

        Assert.Equal(CorrectionKind.NoCorrectionFound, result.Kind);
    }
}
