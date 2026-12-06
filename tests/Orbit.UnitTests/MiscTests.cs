using System.Text.Json;
using Orbit.Core;
using Orbit.Core.Models;
using Orbit.Core.Performance;
using Orbit.Core.Services;
using Orbit.Core.Themes;

namespace Orbit.UnitTests;

public class ThemeTests
{
    public static IEnumerable<object[]> ThemeFiles() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "themes"), "*.json").Select(f => new object[] { Path.GetFileName(f) });

    private static ThemeDefinition Load(string file) =>
        JsonSerializer.Deserialize<ThemeDefinition>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "themes", file)), OrbitJson.Options)!;

    [Fact]
    public void Eleven_factory_themes_exist() => Assert.Equal(11, ThemeFiles().Count());

    [Theory]
    [MemberData(nameof(ThemeFiles))]
    public void Theme_has_all_tokens(string file) => Assert.Empty(ThemeValidator.MissingTokens(Load(file)));

    [Theory]
    [MemberData(nameof(ThemeFiles))]
    public void Theme_meets_contrast_at_default_and_minimum_opacity(string file)
    {
        var t = Load(file);
        Assert.Empty(ThemeValidator.CheckContrast(t, 0.86));
        Assert.Empty(ThemeValidator.CheckContrast(t, 0.55));
    }

    [Fact]
    public void Contrast_checker_flags_bad_accent()
    {
        var t = Load("orbital-titanium.json");
        Assert.NotEmpty(ThemeValidator.CheckContrast(t, 1, "#2A3441"));
    }

    [Fact]
    public void Contrast_ratio_black_white_is_21() =>
        Assert.Equal(21, ColorUtil.ContrastRatio(new Rgb(0, 0, 0), new Rgb(255, 255, 255)), 1);
}

public class PerformanceTests
{
    [Fact]
    public void Eco_disables_expensive_effects()
    {
        var p = EffectProfile.Resolve(PerformanceMode.Eco, new AppearanceSettings());
        Assert.False(p.UseBlurredBackdrop);
        Assert.Equal(0, p.ShadowBlur);
    }

    [Fact]
    public void Studio_silence_mutes_and_freezes()
    {
        var p = EffectProfile.Resolve(PerformanceMode.Premium, new AppearanceSettings(), studioSilence: true);
        Assert.False(p.SoundsAllowed);
        Assert.False(p.AnimationsEnabled);
    }

    [Fact]
    public void Reduced_motion_disables_animation() =>
        Assert.False(EffectProfile.Resolve(PerformanceMode.Balanced, new AppearanceSettings { ReducedMotion = true }).AnimationsEnabled);

    [Fact]
    public void Governor_has_hysteresis()
    {
        var g = new AdaptiveGovernor(PerformanceMode.Premium, TimeSpan.FromMinutes(1));
        var t = DateTimeOffset.UnixEpoch.AddHours(1);
        var busy = new SystemSample(90, 50, false, 100, false);
        var calm = new SystemSample(5, 40, false, 100, false);
        // One spike does nothing.
        Assert.Equal(PerformanceMode.Premium, g.Observe(busy, t));
        Assert.Equal(PerformanceMode.Premium, g.Observe(calm, t.AddSeconds(5)));
        // Sustained pressure downgrades once.
        for (var i = 0; i < 3; i++) g.Observe(busy, t.AddSeconds(10 + i * 5));
        Assert.Equal(PerformanceMode.Balanced, g.Current);
        // Further pressure within hold time does not downgrade again.
        for (var i = 0; i < 3; i++) g.Observe(busy, t.AddSeconds(30 + i * 5));
        Assert.Equal(PerformanceMode.Balanced, g.Current);
        // Long calm after hold time upgrades back.
        for (var i = 0; i < 6; i++) g.Observe(calm, t.AddMinutes(3).AddSeconds(i * 5));
        Assert.Equal(PerformanceMode.Premium, g.Current);
    }
}

public class OrganizeTests
{
    [Theory]
    [InlineData("REAPER", @"C:\Program Files\REAPER\reaper.exe", "Audio")]
    [InlineData("Ableton Live 12 Suite", @"C:\x\Ableton Live 12 Suite.exe", "Audio")]
    [InlineData("Visual Studio Code", @"C:\x\Code.exe", "Development")]
    [InlineData("Google Chrome", @"C:\x\chrome.exe", "Internet")]
    [InlineData("Steam", @"C:\x\steam.exe", "Games")]
    [InlineData("Mystery", @"C:\x\mystery.exe", "Other")]
    public void Categorizes_apps(string name, string target, string expected) =>
        Assert.Equal(expected, SmartOrganize.Categorize(new OrbitItem { DisplayName = name, Target = target, Kind = ItemKind.Shortcut }));

    [Fact]
    public void Documents_and_folders()
    {
        Assert.Equal("Documents", SmartOrganize.Categorize(new OrbitItem { Kind = ItemKind.File, Target = @"C:\a\b.pdf" }));
        Assert.Equal("Folders", SmartOrganize.Categorize(new OrbitItem { Kind = ItemKind.Folder, Target = @"C:\a" }));
    }

    [Fact]
    public void Build_panels_groups_by_category()
    {
        var items = new[]
        {
            new OrbitItem { DisplayName = "Reaper", Target = "reaper.exe" },
            new OrbitItem { DisplayName = "Audacity", Target = "audacity.exe" },
            new OrbitItem { DisplayName = "Chrome", Target = "chrome.exe" },
        };
        var panels = SmartOrganize.BuildPanels(SmartOrganize.Suggest(items), k => k);
        Assert.Equal(2, panels.Count);
        Assert.Equal("Audio", panels[0].Title);
        Assert.Equal(2, panels[0].Items.Count);
    }
}

public class UtilityTests
{
    [Fact]
    public void Undo_redo()
    {
        var u = new UndoStack<int>(x => x);
        u.Push(1);
        u.Push(2);
        var cur = 3;
        cur = u.Undo(cur); Assert.Equal(2, cur);
        cur = u.Undo(cur); Assert.Equal(1, cur);
        cur = u.Redo(cur); Assert.Equal(2, cur);
        Assert.True(u.CanRedo);
        u.Push(cur);
        Assert.False(u.CanRedo);
    }

    [Theory]
    [InlineData("reaper.exe", true)]
    [InlineData("REAPER", true)]
    [InlineData("Ableton Live 12 Suite.exe", true)]
    [InlineData("Cubase14.exe", true)]
    [InlineData("chrome.exe", false)]
    public void Process_matching(string name, bool expected) =>
        Assert.Equal(expected, ProcessNameMatcher.Matches(name, new StudioSilenceSettings().Executables));

    [Fact]
    public void Hotkeys_parse_and_detect_conflicts()
    {
        Assert.True(HotkeyParser.TryParse("Ctrl+Alt+Space", out var g));
        Assert.Equal(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, g.Modifiers);
        Assert.False(HotkeyParser.TryParse("A", out _)); // no modifier
        Assert.False(HotkeyParser.TryParse("Ctrl+A+B", out _));
        var conflicts = HotkeyParser.FindConflicts(new Dictionary<string, string> { ["a"] = "Ctrl+Alt+G", ["b"] = "alt+ctrl+g", ["c"] = "Ctrl+K" });
        Assert.Single(conflicts);
    }

    [Fact]
    public void Default_hotkeys_do_not_conflict()
    {
        var h = new HotkeySettings();
        var map = typeof(HotkeySettings).GetProperties().ToDictionary(p => p.Name, p => (string)p.GetValue(h)!);
        Assert.Empty(HotkeyParser.FindConflicts(map));
    }

    [Fact]
    public void Removing_panel_item_never_touches_file()
    {
        var file = Path.GetTempFileName();
        try
        {
            var p = new OrbitPanel { Items = [new OrbitItem { Kind = ItemKind.File, Target = file }] };
            p.Items.RemoveAt(0);
            Assert.True(File.Exists(file));
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Duplicate_space_gets_new_ids()
    {
        var s = new DefaultConfigFactory().CreateDefault().Spaces[0];
        var d = s.Duplicate("Copia");
        Assert.NotEqual(s.Id, d.Id);
        Assert.NotEqual(s.Panels[0].Id, d.Panels[0].Id);
        Assert.NotEqual(s.Panels[0].Items[0].Id, d.Panels[0].Items[0].Id);
    }
}
