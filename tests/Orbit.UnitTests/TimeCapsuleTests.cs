using Orbit.Core.Services;

namespace Orbit.UnitTests;

public sealed class TimeCapsuleTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "orbit-caps-" + Guid.NewGuid().ToString("N"));
    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void Create_list_restore_rename_delete()
    {
        var tc = new TimeCapsule(_dir);
        var c = new DefaultConfigFactory().CreateDefault();
        c.Spaces[0].Name = "Snapshot";
        var info = tc.Create(c, "Antes del cambio");
        Assert.Single(tc.List());
        Assert.Equal("Snapshot", tc.Restore(info.Id).Spaces[0].Name);
        tc.Rename(info.Id, "Renombrada");
        Assert.Equal("Renombrada", tc.List()[0].Name);
        tc.Delete(info.Id);
        Assert.Empty(tc.List());
    }

    [Fact]
    public void Import_rejects_foreign_or_malicious_files()
    {
        var tc = new TimeCapsule(_dir);
        var bad = Path.Combine(_dir, "evil.json");
        File.WriteAllText(bad, "{\"format\":\"something-else\",\"config\":{}}");
        Assert.Throws<InvalidDataException>(() => tc.Import(bad));
        File.WriteAllText(bad, "not json");
        Assert.Throws<InvalidDataException>(() => tc.Import(bad));
    }

    [Fact]
    public void Export_then_import_creates_copy()
    {
        var tc = new TimeCapsule(_dir);
        var info = tc.Create(new DefaultConfigFactory().CreateDefault(), "Base");
        var exported = Path.Combine(_dir, "..", "orbit-export-" + Guid.NewGuid().ToString("N") + ".orbitcapsule");
        tc.Export(info.Id, exported);
        try
        {
            var imported = tc.Import(exported);
            Assert.NotEqual(info.Id, imported.Id);
            Assert.Equal(2, tc.List().Count);
        }
        finally { File.Delete(exported); }
    }

    [Fact]
    public void Ids_with_traversal_are_rejected()
    {
        var tc = new TimeCapsule(_dir);
        Assert.Throws<ArgumentException>(() => tc.Delete("../../etc"));
    }

    [Fact]
    public void Prune_keeps_only_recent_automatic()
    {
        var tc = new TimeCapsule(_dir);
        var c = new DefaultConfigFactory().CreateDefault();
        for (var i = 0; i < 5; i++) tc.Create(c, "auto" + i, automatic: true);
        tc.Create(c, "manual");
        tc.PruneAutomatic(2);
        Assert.Equal(3, tc.List().Count);
    }
}
