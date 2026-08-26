using SpellChecker.Core.Dictionary;

namespace SpellChecker.Core.Tests.Dictionary;

public class SpellingDictionaryTests
{
    private static List<int> Ids(ReadOnlySpan<int> span)
    {
        var list = new List<int>(span.Length);
        foreach (int id in span)
        {
            list.Add(id);
        }

        return list;
    }

    [Fact]
    public void TryGetId_IsCaseInsensitive_ButStoresDictionaryCasing()
    {
        var dictionary = SpellingDictionary.Build(new[] { "Rain" });

        Assert.True(dictionary.TryGetId("rain", out int id));
        Assert.Equal("Rain", dictionary.GetWord(id));
        Assert.Equal("rain", dictionary.GetLowerWord(id));
    }

    [Fact]
    public void TryGetId_UnknownWord_ReturnsFalse()
    {
        var dictionary = SpellingDictionary.Build(new[] { "rain" });

        Assert.False(dictionary.TryGetId("plain", out _));
    }

    [Fact]
    public void Build_DuplicateWordsCaseInsensitive_KeepsFirstOccurrenceCasingAndOrder()
    {
        var dictionary = SpellingDictionary.Build(new[] { "cat", "dog", "CAT" });

        Assert.Equal(2, dictionary.Count);

        Assert.True(dictionary.TryGetId("cat", out int cat));
        Assert.Equal("cat", dictionary.GetWord(cat));
        Assert.Equal(0, cat);

        Assert.True(dictionary.TryGetId("dog", out int dog));
        Assert.Equal(1, dog);
    }

    [Fact]
    public void GetWordsOneDeletionFrom_FindsSourceWordsThatShrinkToVariant()
    {
        var dictionary = SpellingDictionary.Build(new[] { "plain" });

        // Deleting 'p' from "plain" yields "lain".
        List<int> matches = Ids(dictionary.GetWordsOneDeletionFrom("lain"));

        int id = Assert.Single(matches);
        Assert.Equal("plain", dictionary.GetWord(id));
    }

    [Fact]
    public void GetWordsOneDeletionFrom_NoMatch_ReturnsEmpty()
    {
        var dictionary = SpellingDictionary.Build(new[] { "plain" });

        Assert.Empty(Ids(dictionary.GetWordsOneDeletionFrom("zzzz")));
    }

    [Fact]
    public void GetWordsOneDeletionFrom_ReturnsIdsInAscendingDictionaryOrder()
    {
        // "bat", "cat" and "eat" all reduce to "at" by a single deletion; postings must come back
        // in dictionary order, which is what makes multi-correction ordering correct.
        var dictionary = SpellingDictionary.Build(new[] { "eat", "bat", "cat" });

        List<int> matches = Ids(dictionary.GetWordsOneDeletionFrom("at"));

        Assert.Equal(new[] { 0, 1, 2 }, matches);
        Assert.Equal(new[] { "eat", "bat", "cat" }, matches.Select(dictionary.GetWord));
    }

    [Fact]
    public void GetWordsOneDeletionFrom_HandlesRepeatedCharactersWithoutDuplicatePostings()
    {
        // Both deletions of "aa" produce "a"; the word must be listed once, not twice.
        var dictionary = SpellingDictionary.Build(new[] { "aa" });

        Assert.Single(Ids(dictionary.GetWordsOneDeletionFrom("a")));
    }

    [Fact]
    public void Build_EmptyDictionary_ProducesNoMatches()
    {
        var dictionary = SpellingDictionary.Build(Array.Empty<string>());

        Assert.Equal(0, dictionary.Count);
        Assert.False(dictionary.TryGetId("anything", out _));
        Assert.Empty(Ids(dictionary.GetWordsOneDeletionFrom("a")));
    }

    [Fact]
    public void Build_IdsReflectFirstAppearanceOfDistinctWordsOnly()
    {
        var dictionary = SpellingDictionary.Build(new[] { "main", "mainly", "main", "pain" });

        dictionary.TryGetId("main", out int main);
        dictionary.TryGetId("mainly", out int mainly);
        dictionary.TryGetId("pain", out int pain);

        Assert.Equal(0, main);
        Assert.Equal(1, mainly);
        Assert.Equal(2, pain); // not 3: the repeated "main" did not consume an id.
    }

    [Fact]
    public void Alphabet_ContainsExactlyTheDistinctLowercasedLetters()
    {
        var dictionary = SpellingDictionary.Build(new[] { "Cab", "BAC" });

        Assert.Equal(new[] { 'a', 'b', 'c' }, dictionary.Alphabet.ToArray().OrderBy(c => c));
    }

    [Fact]
    public void MaxWordLength_ReflectsLongestEntry()
    {
        var dictionary = SpellingDictionary.Build(new[] { "a", "abcd", "ab" });

        Assert.Equal(4, dictionary.MaxWordLength);
    }
}
