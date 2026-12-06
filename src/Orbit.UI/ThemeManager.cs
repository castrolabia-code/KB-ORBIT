using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Orbit.Core;
using Orbit.Core.Models;
using Orbit.Core.Performance;
using Orbit.Core.Services;
using Orbit.Core.Themes;

namespace Orbit.UI;

/// <summary>
/// Turns a <see cref="ThemeDefinition"/> plus the user's appearance settings into the resource
/// tokens every control binds to (DynamicResource). This is the only place that produces colours,
/// so no component defines its own palette.
/// </summary>
public sealed class ThemeManager
{
    private readonly ResourceDictionary _target;
    private readonly Dictionary<string, ThemeDefinition> _themes = new(StringComparer.OrdinalIgnoreCase);

    public ThemeManager(ResourceDictionary target) => _target = target;

    public IReadOnlyCollection<ThemeDefinition> Themes => _themes.Values;
    public ThemeDefinition Current { get; private set; } = new();
    public event Action? ThemeApplied;

    public void LoadFrom(params string[] directories)
    {
        foreach (var dir in directories.Where(Directory.Exists))
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*.json"))
            {
                try
                {
                    if (new FileInfo(f).Length > 256 * 1024) continue;
                    var t = JsonSerializer.Deserialize<ThemeDefinition>(File.ReadAllText(f), OrbitJson.Options);
                    if (t is not null && !string.IsNullOrWhiteSpace(t.Id) && ThemeValidator.MissingTokens(t).Count == 0)
                    {
                        _themes[t.Id] = t;
                    }
                }
                catch (JsonException) { }
                catch (IOException) { }
            }
        }
    }

    public ThemeDefinition Get(string id) =>
        _themes.TryGetValue(id, out var t) ? t : _themes.GetValueOrDefault("orbital-titanium") ?? _themes.Values.FirstOrDefault() ?? Fallback();

    public static readonly string[] FactoryOrder = ["neon-pulse", "synthwave", "cyber-grid", "aurora", "nebula", "orbital-titanium", "arctic", "carbon", "deep-space", "industrial", "absolute-minimal"];

    public IEnumerable<ThemeDefinition> Ordered() =>
        _themes.Values.OrderBy(t => Array.IndexOf(FactoryOrder, t.Id) is var i && i < 0 ? 99 : i).ThenBy(t => t.Name);

    public void Apply(ThemeDefinition theme, AppearanceSettings a, EffectProfile fx)
    {
        Current = theme;
        Color C(string key) => ToColor(theme.Colors.GetValueOrDefault(key) ?? "#808080");
        var accent = a.AccentOverride is not null && ColorUtil.TryParse(a.AccentOverride, out _) ? ToColor(a.AccentOverride) : C("Accent");
        var accentStrong = a.AccentOverride is not null ? Blend(accent, Colors.Black, 0.18) : C("AccentStrong");

        foreach (var key in ThemeDefinition.RequiredTokens)
        {
            var c = key switch { "Accent" => accent, "AccentStrong" => accentStrong, _ => C(key) };
            _target["Orbit.Color." + key] = c;
            _target["Orbit.Brush." + key] = Frozen(new SolidColorBrush(c));
        }

        var light = theme.IsLight;
        var relief = a.Relief * (a.Depth switch { DepthLevel.Low => 0.5, DepthLevel.High => 1.3, _ => 1.0 });
        var opacity = a.SurfaceOpacity;
        var surface = C("Surface");
        var raised = C("SurfaceRaised");
        var hl = C("Highlight");
        var gloss = theme.Material.GetValueOrDefault("gloss", 0.5) * a.Lighting;
        var minimal = theme.Id == "absolute-minimal";

        // Satin surface: a lit top edge fading into the base tone, then a slightly darker foot.
        var top = Blend(raised, hl, light ? 0.10 * relief : 0.10 * relief);
        var bottom = Blend(surface, C("Shadow"), light ? 0.03 * relief : 0.18 * relief);
        _target["Orbit.Brush.SurfaceMaterial"] = minimal
            ? Frozen(new SolidColorBrush(WithAlpha(surface, opacity)))
            : Frozen(Gradient(90, (WithAlpha(top, opacity), 0), (WithAlpha(surface, opacity), 0.45), (WithAlpha(bottom, opacity), 1)));
        _target["Orbit.Brush.SurfaceSolid"] = Frozen(new SolidColorBrush(surface));
        _target["Orbit.Brush.SurfaceRaisedMaterial"] = Frozen(Gradient(90, (Blend(raised, hl, 0.08 * relief), 0), (raised, 1)));
        _target["Orbit.Brush.SurfaceSheen"] = (fx.UseGloss && !minimal)
            ? Frozen(Gradient(90, (Color.FromArgb((byte)(255 * Math.Clamp(gloss * 0.16, 0, 0.3)), 255, 255, 255), 0), (Color.FromArgb(0, 255, 255, 255), 0.38)))
            : Brushes.Transparent;
        _target["Orbit.Brush.RimLight"] = minimal
            ? Frozen(new SolidColorBrush(C("Border")))
            : Frozen(Gradient(90,
                (WithAlpha(hl, Math.Clamp(0.22 + 0.45 * relief, 0, 0.9) * (light ? 0.9 : 0.6)), 0),
                (WithAlpha(C("Border"), 0.9), 0.35),
                (WithAlpha(Blend(C("Border"), C("Shadow"), 0.4), 0.9), 1)));
        _target["Orbit.Brush.ShadowPlate"] = Frozen(new SolidColorBrush(WithAlpha(C("Background"), Math.Min(1, opacity * 0.85))));
        _target["Orbit.Brush.DockMaterial"] = minimal
            ? Frozen(new SolidColorBrush(WithAlpha(surface, 0.97)))
            : Frozen(Gradient(90, (WithAlpha(Blend(raised, hl, 0.14 * relief), Math.Min(1, opacity + 0.06)), 0), (WithAlpha(Blend(surface, C("Shadow"), 0.1), Math.Min(1, opacity + 0.06)), 1)));
        _target["Orbit.Brush.TabStrip"] = Frozen(new SolidColorBrush(WithAlpha(C("Background"), light ? 0.55 : 0.5)));
        _target["Orbit.Brush.Hover"] = Frozen(new SolidColorBrush(WithAlpha(C("TextPrimary"), light ? 0.06 : 0.08)));
        _target["Orbit.Brush.Pressed"] = Frozen(new SolidColorBrush(WithAlpha(C("TextPrimary"), light ? 0.11 : 0.14)));
        _target["Orbit.Brush.Selected"] = Frozen(new SolidColorBrush(WithAlpha(accent, light ? 0.14 : 0.18)));
        _target["Orbit.Brush.AccentSoft"] = Frozen(new SolidColorBrush(WithAlpha(accent, 0.22)));
        _target["Orbit.Brush.AccentGlow"] = Frozen(new RadialGradientBrush(WithAlpha(accent, 0.45), WithAlpha(accent, 0)));
        _target["Orbit.Brush.AccentBar"] = Frozen(Gradient(0, (accentStrong, 0), (accent, 0.5), (accentStrong, 1)));
        _target["Orbit.Brush.Scrim"] = Frozen(new SolidColorBrush(WithAlpha(C("Background"), 0.55)));
        _target["Orbit.Brush.Field"] = Frozen(new SolidColorBrush(light ? WithAlpha(Colors.White, 0.85) : WithAlpha(C("SurfaceSunken"), 0.9)));
        _target["Orbit.Brush.Track"] = Frozen(new SolidColorBrush(WithAlpha(C("TextPrimary"), light ? 0.14 : 0.16)));

        // Neon layer: a second accent drives gradients, rims and glows. Themes without Accent2 get a
        // derived partner hue so every theme has colour, but only "neon" themes light their rims.
        var neon = Math.Clamp(theme.Material.GetValueOrDefault("neon", 0), 0, 1) * (minimal ? 0 : 1);
        var accent2 = theme.Colors.TryGetValue("Accent2", out var a2) && ColorUtil.TryParse(a2, out _) ? ToColor(a2) : Blend(accent, hl, 0.45);
        _target["Orbit.Color.Accent2"] = accent2;
        _target["Orbit.Brush.Accent2"] = Frozen(new SolidColorBrush(accent2));
        _target["Orbit.Theme.Neon"] = neon > 0.01;
        _target["Orbit.Brush.NeonGradient"] = Frozen(Gradient(0, (accent, 0), (accent2, 1)));
        _target["Orbit.Brush.NeonGradientSoft"] = Frozen(Gradient(0, (WithAlpha(accent, 0.30), 0), (WithAlpha(accent2, 0.22), 1)));
        _target["Orbit.Brush.HeroGradient"] = Frozen(Diagonal(
            (WithAlpha(accent, light ? 0.22 : 0.42), 0), (WithAlpha(Blend(accent, accent2, 0.5), light ? 0.14 : 0.24), 0.55), (WithAlpha(accent2, light ? 0.10 : 0.30), 1)));
        _target["Orbit.Brush.NeonRim"] = neon > 0.01
            ? Frozen(Diagonal((WithAlpha(accent, 0.55 + 0.35 * neon), 0), (WithAlpha(C("Border"), 0.7), 0.5), (WithAlpha(accent2, 0.45 + 0.35 * neon), 1)))
            : _target["Orbit.Brush.RimLight"];
        if (neon > 0.01)
        {
            _target["Orbit.Brush.AccentBar"] = Frozen(Gradient(0, (accent, 0), (accent2, 1)));
            _target["Orbit.Brush.Selected"] = Frozen(Gradient(0, (WithAlpha(accent, 0.30), 0), (WithAlpha(accent2, 0.16), 1)));
            _target["Orbit.Brush.TabStrip"] = Frozen(Gradient(0, (WithAlpha(C("Background"), 0.62), 0), (WithAlpha(Blend(C("Background"), accent, 0.10), 0.62), 1)));
        }
        // Per-panel colour washes (header tint + underline) so panels are not all the same tone.
        var hues = new[] { accent, accent2, Blend(accent, accent2, 0.5) };
        for (var i = 0; i < hues.Length; i++)
        {
            _target["Orbit.Brush.PanelWash" + i] = minimal
                ? Brushes.Transparent
                : Frozen(Gradient(0, (WithAlpha(hues[i], light ? 0.16 : 0.26 + 0.10 * neon), 0), (WithAlpha(hues[i], 0), 0.85)));
            _target["Orbit.Brush.PanelLine" + i] = Frozen(Gradient(0, (WithAlpha(hues[i], 0.9), 0), (WithAlpha(hues[i], 0.05), 1)));
        }
        _target["Orbit.Effect.NeonGlow"] = fx.UseGloss && !minimal
            ? Frozen(new DropShadowEffect { BlurRadius = 18 + 10 * neon, ShadowDepth = 0, Opacity = 0.55 + 0.35 * neon, Color = accent, RenderingBias = RenderingBias.Performance })
            : null!;
        _target["Orbit.Effect.NeonGlow2"] = fx.UseGloss && !minimal
            ? Frozen(new DropShadowEffect { BlurRadius = 18 + 10 * neon, ShadowDepth = 0, Opacity = 0.55 + 0.35 * neon, Color = accent2, RenderingBias = RenderingBias.Performance })
            : null!;

        _target["Orbit.Radius"] = new CornerRadius(a.CornerRadius);
        _target["Orbit.Radius.Small"] = new CornerRadius(Math.Max(2, a.CornerRadius * 0.55));
        _target["Orbit.Radius.Large"] = new CornerRadius(a.CornerRadius * 1.3);
        _target["Orbit.Radius.Pill"] = new CornerRadius(999);
        _target["Orbit.IconSize"] = a.IconSize;
        _target["Orbit.TileWidth"] = a.IconSize + 48;
        _target["Orbit.IconSpacing"] = new Thickness(a.IconSpacing / 2);
        _target["Orbit.FontFamily"] = new FontFamily(a.FontFamily);
        var s = a.TextScale;
        _target["Orbit.FontSize.Caption"] = 11.0 * s;
        _target["Orbit.FontSize.Body"] = 13.0 * s;
        _target["Orbit.FontSize.Subtitle"] = 15.0 * s;
        _target["Orbit.FontSize.Title"] = 20.0 * s;
        _target["Orbit.FontSize.Display"] = 30.0 * s;
        _target["Orbit.FontSize.Hero"] = 64.0 * s;

        _target["Orbit.Effect.Shadow"] = fx.ShadowBlur > 0.5 && !minimal
            ? Frozen(new DropShadowEffect { BlurRadius = fx.ShadowBlur, ShadowDepth = fx.ShadowDepth, Direction = 270, Opacity = fx.ShadowOpacity * (light ? 0.6 : 1), Color = C("Shadow"), RenderingBias = RenderingBias.Performance })
            : null!;
        _target["Orbit.Effect.ShadowSoft"] = fx.ShadowBlur > 0.5 && !minimal
            ? Frozen(new DropShadowEffect { BlurRadius = fx.ShadowBlur * 0.5, ShadowDepth = fx.ShadowDepth * 0.4, Direction = 270, Opacity = fx.ShadowOpacity * 0.7 * (light ? 0.6 : 1), Color = C("Shadow"), RenderingBias = RenderingBias.Performance })
            : null!;
        _target["Orbit.Effect.AccentGlow"] = fx.UseGloss && !minimal
            ? Frozen(new DropShadowEffect { BlurRadius = 14, ShadowDepth = 0, Opacity = 0.55, Color = accent, RenderingBias = RenderingBias.Performance })
            : null!;
        _target["Orbit.Theme.IsLight"] = light;

        Motion.Enabled = fx.AnimationsEnabled;
        Motion.Scale = fx.AnimationScale;
        ThemeApplied?.Invoke();
    }

    public static Color ToColor(string hex) => ColorUtil.TryParse(hex, out var c) ? Color.FromRgb(c.R, c.G, c.B) : Colors.Gray;

    public static Color WithAlpha(Color c, double a) => Color.FromArgb((byte)Math.Round(255 * Math.Clamp(a, 0, 1)), c.R, c.G, c.B);

    public static Color Blend(Color a, Color b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
    }

    private static LinearGradientBrush Gradient(double angle, params (Color C, double O)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle >= 90 ? new Point(0, 1) : new Point(1, 0) };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
        return b;
    }

    private static LinearGradientBrush Diagonal(params (Color C, double O)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        foreach (var (c, o) in stops) b.GradientStops.Add(new GradientStop(c, o));
        return b;
    }

    private static T Frozen<T>(T f) where T : Freezable
    {
        f.Freeze();
        return f;
    }

    private static ThemeDefinition Fallback() => new()
    {
        Id = "orbital-titanium",
        Name = "Orbital Titanium",
        Colors = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Background"] = "#141B23", ["BackgroundAlt"] = "#202832", ["Surface"] = "#202832", ["SurfaceRaised"] = "#2A3440",
            ["SurfaceSunken"] = "#161D25", ["Border"] = "#3A4654", ["BorderStrong"] = "#596B7B", ["Highlight"] = "#A9B6C3",
            ["TextPrimary"] = "#EAF2F7", ["TextSecondary"] = "#A9B6C3", ["TextDisabled"] = "#657482", ["Accent"] = "#79C9F2",
            ["AccentStrong"] = "#4FB3E8", ["AccentText"] = "#0B1620", ["Success"] = "#6FD3A6", ["Warning"] = "#E8B866",
            ["Error"] = "#F07C7C", ["Shadow"] = "#000000",
        },
    };
}
