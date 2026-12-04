using System.Text.RegularExpressions;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Search;
using Orbit.Core.Security;
using Orbit.Core.Services;
using Xunit;

namespace Orbit.UnitTests;

public class LocalizationTests
{
    private static readonly string Dir = Path.Combine(AppContext.BaseDirectory, "i18n");

    [Fact]
    public void Spanish_and_english_have_the_same_keys_and_no_empty_values()
    {
        var es = Loc.Read(Path.Combine(Dir, "es.json"));
        var en = Loc.Read(Path.Combine(Dir, "en.json"));
        Assert.NotEmpty(es);
        Assert.Empty(es.Keys.Except(en.Keys));
        Assert.Empty(en.Keys.Except(es.Keys));
        Assert.DoesNotContain(es, kv => string.IsNullOrWhiteSpace(kv.Value));
        Assert.DoesNotContain(en, kv => string.IsNullOrWhiteSpace(kv.Value));
    }

    [Fact]
    public void Format_placeholders_match_between_languages()
    {
        var es = Loc.Read(Path.Combine(Dir, "es.json"));
        var en = Loc.Read(Path.Combine(Dir, "en.json"));
        static string Holes(string s) => string.Join(",", Regex.Matches(s, @"\{(\d+)").Select(m => m.Groups[1].Value).Distinct().Order());
        foreach (var (k, v) in es) Assert.True(Holes(v) == Holes(en[k]), $"placeholder mismatch in {k}");
    }

    [Fact]
    public void Dynamic_key_families_are_complete()
    {
        var en = Loc.Read(Path.Combine(Dir, "en.json"));
        var expected = new List<string>();
        expected.AddRange(Enum.GetNames<SortMode>().Select(n => "sort." + n));
        expected.AddRange(Enum.GetNames<PanelSize>().Select(n => "size." + n));
        expected.AddRange(Enum.GetNames<SearchCategory>().Select(n => "category." + n));
        expected.AddRange(Enum.GetNames<PerformanceMode>().SelectMany(n => new[] { "perf." + n, "perf.desc." + n }));
        expected.AddRange(Enum.GetNames<Edge>().Select(n => "edge." + n));
        expected.AddRange(Enum.GetNames<DepthLevel>().Select(n => "depth." + n));
        expected.AddRange(Enum.GetNames<TabPlacement>().Select(n => "placement." + n));
        expected.AddRange(Enum.GetNames<DockAlignment>().Select(n => "align." + n));
        expected.AddRange(SmartOrganize.Categories.Select(c => "organize.cat." + c));
        expected.AddRange(SystemTools.Map.Keys.Select(k => "tool." + k));
        foreach (var ev in new[] { "hover", "confirm", "tab_open", "space_switch", "panel_open", "panel_close", "widget_expand", "widget_collapse", "save", "lock", "unlock", "error", "ghost", "theme_change", "startup" })
        {
            expected.Add("sound.ev." + ev);
        }
        foreach (var c in new[] { "hybrid", "pneumatic", "spaceship", "magnetic", "digital" }) { expected.Add("collection." + c); expected.Add("collection." + c + ".desc"); }
        var missing = expected.Where(k => !en.ContainsKey(k)).ToList();
        Assert.True(missing.Count == 0, "missing: " + string.Join(", ", missing));
    }

    [Fact]
    public void Missing_keys_fall_back_to_the_key_itself()
    {
        Loc.Load(Dir, "es");
        Assert.Equal("no.such.key", Loc.T("no.such.key"));
        Assert.Equal("Tu universo. Tu espacio de trabajo.", Loc.T("brand.slogan"));
        Loc.SetLanguage("en");
        Assert.Equal("Your universe. Your workspace.", Loc.T("brand.slogan"));
    }
}
