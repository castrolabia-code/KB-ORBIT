using Orbit.Core.Models;

namespace Orbit.Core.Themes;

/// <summary>A complete visual theme. Themes are data only: they can never contain code.</summary>
public sealed class ThemeDefinition
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsLight { get; set; }
    public string Wallpaper { get; set; } = string.Empty;
    public DepthLevel DefaultDepth { get; set; } = DepthLevel.Medium;
    /// <summary>Semantic colour tokens (#RRGGBB). See docs/design/tokens.md for the list.</summary>
    public Dictionary<string, string> Colors { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Material hints: gloss (0-1), metal (0-1), glass (0-1).</summary>
    public Dictionary<string, double> Material { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] RequiredTokens =
    [
        "Background", "BackgroundAlt", "Surface", "SurfaceRaised", "SurfaceSunken", "Border", "BorderStrong",
        "Highlight", "TextPrimary", "TextSecondary", "TextDisabled", "Accent", "AccentStrong", "AccentText",
        "Success", "Warning", "Error", "Shadow",
    ];
}

public sealed record ContrastIssue(string Foreground, string Background, double Ratio, double Required);

public static class ThemeValidator
{
    public static IReadOnlyList<string> MissingTokens(ThemeDefinition t) =>
        ThemeDefinition.RequiredTokens.Where(k => !t.Colors.TryGetValue(k, out var v) || !ColorUtil.TryParse(v, out _)).ToList();

    /// <summary>Checks body text against every surface it can appear on, given the effective surface opacity.</summary>
    public static IReadOnlyList<ContrastIssue> CheckContrast(ThemeDefinition t, double surfaceOpacity = 1.0, string? accentOverride = null)
    {
        var issues = new List<ContrastIssue>();
        Rgb Get(string k) => ColorUtil.TryParse(t.Colors.GetValueOrDefault(k), out var c) ? c : default;
        var bg = Get("Background");
        foreach (var surfaceKey in new[] { "Surface", "SurfaceRaised" })
        {
            var surface = ColorUtil.Over(Get(surfaceKey), surfaceOpacity, bg);
            Check("TextPrimary", surfaceKey, Get("TextPrimary"), surface, 7.0);
            Check("TextSecondary", surfaceKey, Get("TextSecondary"), surface, 4.5);
        }
        var accent = accentOverride is not null && ColorUtil.TryParse(accentOverride, out var ao) ? ao : Get("Accent");
        Check("AccentText", "Accent", Get("AccentText"), accent, 4.5);
        Check("Accent", "Surface", accent, ColorUtil.Over(Get("Surface"), surfaceOpacity, bg), 3.0);
        return issues;

        void Check(string fgName, string bgName, Rgb fg, Rgb b, double required)
        {
            var r = ColorUtil.ContrastRatio(fg, b);
            if (r + 1e-9 < required)
            {
                issues.Add(new ContrastIssue(fgName, bgName, Math.Round(r, 2), required));
            }
        }
    }
}
