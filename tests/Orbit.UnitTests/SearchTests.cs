using Orbit.Core.Models;
using Orbit.Core.Search;

namespace Orbit.UnitTests;

public class SearchTests
{
    [Theory]
    [InlineData("calc", "Calculadora")]
    [InlineData("musica", "Música")]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("studio", "Visual Studio Code")]
    [InlineData("photshop", "Adobe Photoshop")]
    [InlineData("phtoshop", "Photoshop")]
    public void Matches(string q, string candidate) => Assert.True(FuzzyMatcher.Score(q, candidate) > 0);

    [Theory]
    [InlineData("xyz", "Calculadora")]
    [InlineData("zz", "Reaper")]
    public void Rejects(string q, string candidate) => Assert.Equal(0, FuzzyMatcher.Score(q, candidate));

    [Fact]
    public void Prefix_beats_substring()
    {
        Assert.True(FuzzyMatcher.Score("rea", "Reaper") > FuzzyMatcher.Score("rea", "Area 51"));
    }

    [Fact]
    public void Index_ranks_and_dedupes()
    {
        var idx = new SearchIndex();
        idx.Replace(SearchCategory.Application,
        [
            new("Reaper", null, SearchCategory.Application, @"C:\a\reaper.lnk", ItemKind.Shortcut),
            new("Reaper", null, SearchCategory.Application, @"C:\a\reaper.lnk", ItemKind.Shortcut),
            new("Reason 13", null, SearchCategory.Application, @"C:\a\reason.lnk", ItemKind.Shortcut),
        ]);
        var r = idx.Query("rea");
        Assert.Equal(2, r.Count);
        Assert.Equal("Reaper", r[0].Entry.Title);
    }

    [Fact]
    public void Favorites_are_boosted()
    {
        var idx = new SearchIndex();
        idx.Replace(SearchCategory.Application,
        [
            new("Reaper", null, SearchCategory.Application, "a", ItemKind.Shortcut),
            new("Reason", null, SearchCategory.Application, "b", ItemKind.Shortcut),
        ]);
        var r = idx.Query("rea", favorites: new HashSet<string> { "b" });
        Assert.Equal("Reason", r[0].Entry.Title);
    }

    [Fact]
    public void Empty_query_returns_nothing() => Assert.Empty(new SearchIndex().Query("  "));
}
