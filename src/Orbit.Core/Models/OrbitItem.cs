namespace Orbit.Core.Models;

/// <summary>
/// A reference to something launchable. ORBIT only ever stores references:
/// removing an item never touches the file it points to.
/// </summary>
public sealed class OrbitItem
{
    public string Id { get; set; } = NewId.Create();
    public ItemKind Kind { get; set; } = ItemKind.Application;
    public string DisplayName { get; set; } = string.Empty;
    /// <summary>Path, URL or system-tool key.</summary>
    public string Target { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    /// <summary>Optional custom icon (png/ico) chosen by the user.</summary>
    public string? IconPath { get; set; }
    /// <summary>Optional ORBIT minimal glyph (Segoe Fluent code point as text).</summary>
    public string? Glyph { get; set; }
    public string? Category { get; set; }
    public DateTimeOffset? LastUsedUtc { get; set; }
    public int UseCount { get; set; }
    /// <summary>Script-like targets require the user to explicitly trust them before launch.</summary>
    public bool TrustedByUser { get; set; }

    public OrbitItem Clone()
    {
        var c = (OrbitItem)MemberwiseClone();
        c.Id = NewId.Create();
        return c;
    }
}

public static class NewId
{
    public static string Create() => Guid.NewGuid().ToString("N")[..12];
}
