namespace Orbit.Core.Models;

public sealed class OrbitSpace
{
    public string Id { get; set; } = NewId.Create();
    public string Name { get; set; } = "Space";
    /// <summary>Segoe Fluent Icons glyph (e.g. "").</summary>
    public string Glyph { get; set; } = "";
    public bool Hidden { get; set; }
    /// <summary>Theme override for this space; null follows the global theme.</summary>
    public string? ThemeId { get; set; }
    /// <summary>Wallpaper override (absolute path or built-in key "builtin:&lt;theme&gt;").</summary>
    public string? Wallpaper { get; set; }
    public bool UseGlobalDock { get; set; } = true;
    public List<OrbitItem> DockItems { get; set; } = [];
    public bool? SoundsEnabled { get; set; }
    public PerformanceMode? Performance { get; set; }
    /// <summary>Optional monitor device name this space prefers (MultiScreen).</summary>
    public string? PreferredMonitor { get; set; }
    public List<OrbitPanel> Panels { get; set; } = [];

    public OrbitSpace Duplicate(string newName)
    {
        var s = (OrbitSpace)MemberwiseClone();
        s.Id = NewId.Create();
        s.Name = newName;
        s.Panels = Panels.Select(p => p.Duplicate()).ToList();
        s.DockItems = DockItems.Select(i => i.Clone()).ToList();
        return s;
    }
}
