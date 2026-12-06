namespace Orbit.Core.Models;

public sealed class OrbitPanel
{
    public string Id { get; set; } = NewId.Create();
    public string Title { get; set; } = "Panel";
    public string? Glyph { get; set; }
    /// <summary>Position and size in device-independent pixels, relative to the monitor work area.</summary>
    public double X { get; set; } = 48;
    public double Y { get; set; } = 96;
    public double Width { get; set; } = 360;
    public double Height { get; set; } = 240;
    public PanelSize Size { get; set; } = PanelSize.Medium;
    public bool Collapsed { get; set; }
    public bool Locked { get; set; }
    /// <summary>Optional accent override (#RRGGBB). Null uses the theme accent.</summary>
    public string? Accent { get; set; }
    /// <summary>0.4–1.0 surface opacity multiplier.</summary>
    public double Opacity { get; set; } = 1.0;
    /// <summary>Optional personal background for this panel: an image or a looping video (absolute path).</summary>
    public string? Background { get; set; }
    /// <summary>0–0.85 darkening over the panel background so labels stay readable.</summary>
    public double BackgroundDim { get; set; } = 0.45;
    public SortMode Sort { get; set; } = SortMode.Manual;
    public List<OrbitItem> Items { get; set; } = [];

    public OrbitPanel Duplicate()
    {
        var p = (OrbitPanel)MemberwiseClone();
        p.Id = NewId.Create();
        p.Title = Title;
        p.X += 24; p.Y += 24;
        p.Items = Items.Select(i => i.Clone()).ToList();
        return p;
    }
}
