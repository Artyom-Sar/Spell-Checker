namespace SpellChecker.Core.Correction;

/// <summary>
/// Verifies the adjacency restriction for a two-edit correction whose edits are the same type:
/// two deletions, or - viewed from the shorter word - two insertions.
/// </summary>
/// <remarks>
/// <para>
/// A same-type pair transforming <c>longer</c> into <c>shorter</c> is permitted only when the two
/// edited positions are not adjacent. Adjacency is evaluated in the longer string, which is where
/// the two characters actually sit next to each other; that makes the deletion and insertion cases
/// exact mirrors of one another, as they must be, since the two operations are inverses.
/// </para>
/// <para>
/// A word may contain repeated letters, so several distinct position pairs can delete down to the
/// same string. The restriction disqualifies a correction only when <em>every</em> such pair is
/// adjacent, so this searches for the existence of one non-adjacent pair rather than testing a
/// single alignment. Checking the strings directly, rather than trusting the pair of positions
/// that happened to surface the candidate, is what keeps repeated-letter cases correct.
/// </para>
/// </remarks>
public static class DoubleDeletionValidator
{
    /// <summary>
    /// Returns true when some pair of non-adjacent indices of <paramref name="longer"/> can be
    /// removed to yield <paramref name="shorter"/> exactly. Returns false unless
    /// <c>longer.Length == shorter.Length + 2</c>.
    /// </summary>
    public static bool CanRemoveTwoNonAdjacentCharacters(ReadOnlySpan<char> longer, ReadOnlySpan<char> shorter)
    {
        int n = longer.Length;
        if (n != shorter.Length + 2)
        {
            return false;
        }

        // Narrow the search using two necessary conditions. Characters before the first removed
        // index are untouched, so that index cannot exceed the common prefix length. Characters
        // after the second removed index are likewise untouched, so that index cannot precede the
        // start of the common suffix. Both bounds only exclude pairs that could never match, so
        // narrowing is safe; it turns the common case into a handful of probes instead of O(L^2).
        int prefix = 0;
        while (prefix < shorter.Length && longer[prefix] == shorter[prefix])
        {
            prefix++;
        }

        int suffix = 0;
        while (suffix < shorter.Length && longer[n - 1 - suffix] == shorter[shorter.Length - 1 - suffix])
        {
            suffix++;
        }

        int maxFirst = Math.Min(prefix, n - 1);
        int minSecond = n - 1 - suffix;

        for (int first = 0; first <= maxFirst; first++)
        {
            // Starting at first + 2 means adjacent pairs are never even considered.
            for (int second = Math.Max(first + 2, minSecond); second < n; second++)
            {
                if (MatchesWithTwoRemoved(longer, first, second, shorter))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool MatchesWithTwoRemoved(
        ReadOnlySpan<char> longer,
        int firstRemoved,
        int secondRemoved,
        ReadOnlySpan<char> shorter)
    {
        // longer = [0, firstRemoved) + (firstRemoved, secondRemoved) + (secondRemoved, end)
        int middleLength = secondRemoved - firstRemoved - 1;
        return longer[..firstRemoved].SequenceEqual(shorter[..firstRemoved])
            && longer.Slice(firstRemoved + 1, middleLength)
                .SequenceEqual(shorter.Slice(firstRemoved, middleLength))
            && longer[(secondRemoved + 1)..].SequenceEqual(shorter[(secondRemoved - 1)..]);
    }
}
