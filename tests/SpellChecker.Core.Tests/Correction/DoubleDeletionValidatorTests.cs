using SpellChecker.Core.Correction;

namespace SpellChecker.Core.Tests.Correction;

public class DoubleDeletionValidatorTests
{
    [Fact]
    public void RejectsRemovalWhenOnlyAlignmentIsAdjacent()
    {
        // "hints" -> "his" requires deleting 'n' (index 2) and 't' (index 3): adjacent, and the
        // only characters available in "hints" force that exact alignment (single h, i, s).
        Assert.False(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("hints", "his"));
    }

    [Fact]
    public void AcceptsRemovalWhenPositionsAreNonAdjacent()
    {
        // "abcde" -> "ace" by removing 'b' (index 1) and 'd' (index 3): non-adjacent.
        Assert.True(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("abcde", "ace"));
    }

    [Fact]
    public void RejectsRemovalWhenOnlyAlignmentIsAdjacent_NoRepeatedCharacters()
    {
        // "abcde" -> "ade" only via removing 'b' (index 1) and 'c' (index 2): adjacent, and there
        // is no alternate alignment since every character is unique.
        Assert.False(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("abcde", "ade"));
    }

    [Fact]
    public void AcceptsRemovalWhenAlternateNonAdjacentAlignmentExists_EvenIfAnotherIsAdjacent()
    {
        // "aabc" -> "ac": removing (a@0, b@2) is non-adjacent and valid, even though removing
        // (a@1, b@2) would be adjacent. At least one valid alignment is enough.
        Assert.True(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("aabc", "ac"));
    }

    [Fact]
    public void RejectsWhenShorterIsNotASubsequenceAtAll()
    {
        Assert.False(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("abcde", "xyz"));
    }

    [Fact]
    public void PositionsExactlyTwoApart_AreConsideredNonAdjacent()
    {
        // Boundary: removing index 0 ('a') and index 2 ('b') from "axb" leaves "x"; the two
        // positions differ by exactly 2, which must be accepted as non-adjacent.
        Assert.True(DoubleDeletionValidator.CanRemoveTwoNonAdjacentCharacters("axb", "x"));
    }
}
