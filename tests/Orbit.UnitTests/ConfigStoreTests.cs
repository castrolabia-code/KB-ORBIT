using Orbit.Core.Models;
using Orbit.Core.Services;

namespace Orbit.UnitTests;

public sealed class ConfigStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "orbit-tests-" + Guid.NewGuid().ToString("N"));
    private string ConfigPath => Path.Combine(_dir, "orbit.config.json");

    public ConfigStoreTests() => Directory.CreateDirectory(_dir);
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Missing_file_yields_defaults_with_eight_spaces()
    {
        var r = new ConfigStore(ConfigPath, new DefaultConfigFactory()).Load();
        Assert.Equal(ConfigLoadSource.Defaults, r.Source);
        Assert.Equal(8, r.Config.Spaces.Count);
        Assert.Equal("Inicio", r.Config.Spaces[0].Name);
        Assert.NotNull(r.Config.ActiveSpace);
    }

    [Fact]
    public void English_defaults_are_localized()
    {
        var c = new DefaultConfigFactory("en").CreateDefault();
        Assert.Equal("Home", c.Spaces[0].Name);
        Assert.Equal("en", c.Language);
    }

    [Fact]
    public void Save_then_load_roundtrips()
    {
        var store = new ConfigStore(ConfigPath, new DefaultConfigFactory());
        var c = new DefaultConfigFactory().CreateDefault();
        c.Spaces[1].Name = "Proyecto X";
        c.Appearance.ThemeId = "carbon";
        store.Save(c);
        var r = store.Load();
        Assert.Equal(ConfigLoadSource.Primary, r.Source);
        Assert.Equal("Proyecto X", r.Config.Spaces[1].Name);
        Assert.Equal("carbon", r.Config.Appearance.ThemeId);
    }

    [Fact]
    public void Corrupt_primary_falls_back_to_backup_and_is_quarantined()
    {
        var store = new ConfigStore(ConfigPath, new DefaultConfigFactory());
        var c = new DefaultConfigFactory().CreateDefault();
        c.Spaces[0].Name = "First";
        store.Save(c);
        c.Spaces[0].Name = "Second";
        store.Save(c); // .bak now holds "First"
        File.WriteAllText(ConfigPath, "{ this is not json");
        var r = store.Load();
        Assert.Equal(ConfigLoadSource.Backup, r.Source);
        Assert.Equal("First", r.Config.Spaces[0].Name);
        Assert.Single(Directory.GetFiles(_dir, "*.corrupt-*"));
    }

    [Fact]
    public void Corrupt_without_backup_yields_defaults()
    {
        File.WriteAllText(ConfigPath, "[1,2,3]");
        var r = new ConfigStore(ConfigPath, new DefaultConfigFactory()).Load();
        Assert.Equal(ConfigLoadSource.Defaults, r.Source);
    }

    [Fact]
    public void Newer_schema_is_rejected_not_misread()
    {
        Assert.False(ConfigStore.TryParse("{\"schemaVersion\": 99}", out _, out var problem));
        Assert.Contains("newer", problem);
    }

    [Fact]
    public void Unversioned_file_is_migrated()
    {
        Assert.True(ConfigStore.TryParse("{\"theme\":\"arctic\",\"spaces\":[]}", out var c, out _));
        Assert.Equal("arctic", c!.Appearance.ThemeId);
        Assert.Equal(OrbitConfig.CurrentSchemaVersion, c.SchemaVersion);
        Assert.Single(c.Spaces); // validator guarantees one space
    }

    [Fact]
    public void Sanitize_clamps_extreme_values_and_dedupes_ids()
    {
        var c = new OrbitConfig();
        c.Appearance.SurfaceOpacity = 0.01;
        c.Appearance.CornerRadius = double.NaN;
        c.Appearance.AccentOverride = "not-a-color";
        c.Spaces.Add(new OrbitSpace { Id = "same", Name = "  " });
        c.Spaces.Add(new OrbitSpace { Id = "same", Hidden = true });
        c.Spaces[0].Panels.Add(new OrbitPanel { Width = 5, Height = 1e9 });
        ConfigValidator.Sanitize(c);
        Assert.Equal(0.55, c.Appearance.SurfaceOpacity);
        Assert.Equal(14, c.Appearance.CornerRadius);
        Assert.Null(c.Appearance.AccentOverride);
        Assert.NotEqual(c.Spaces[0].Id, c.Spaces[1].Id);
        Assert.Equal("Space", c.Spaces[0].Name);
        Assert.Equal(160, c.Spaces[0].Panels[0].Width);
        Assert.Equal(4000, c.Spaces[0].Panels[0].Height);
    }

    [Fact]
    public void All_hidden_spaces_unhides_first()
    {
        var c = new OrbitConfig();
        c.Spaces.Add(new OrbitSpace { Hidden = true });
        ConfigValidator.Sanitize(c);
        Assert.False(c.Spaces[0].Hidden);
    }

    [Fact]
    public void Disabling_history_clears_recent()
    {
        var c = new DefaultConfigFactory().CreateDefault();
        c.Recent.Add(new RecentEntry { Target = "x" });
        c.Privacy.RecentHistoryEnabled = false;
        ConfigValidator.Sanitize(c);
        Assert.Empty(c.Recent);
    }

    [Fact]
    public void Atomic_write_leaves_no_temp_files()
    {
        AtomicFile.WriteAllText(ConfigPath, "a");
        AtomicFile.WriteAllText(ConfigPath, "b");
        Assert.Equal("b", File.ReadAllText(ConfigPath));
        Assert.Equal("a", File.ReadAllText(ConfigPath + ".bak"));
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }
}
