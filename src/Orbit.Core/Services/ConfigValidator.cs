using Orbit.Core.Models;

namespace Orbit.Core.Services;

/// <summary>
/// Normalises a configuration so that no value can produce an unusable UI:
/// ranges are clamped, ids are made unique, null collections are restored.
/// </summary>
public static class ConfigValidator
{
    public const int MaxSpaces = 64;
    public const int MaxPanelsPerSpace = 64;
    public const int MaxItemsPerPanel = 256;

    public static void Sanitize(OrbitConfig c)
    {
        c.Spaces ??= [];
        c.Dock ??= new();
        c.Dock.Items ??= [];
        c.Appearance ??= new();
        c.Sound ??= new();
        c.Sound.Events ??= new(StringComparer.OrdinalIgnoreCase);
        c.Sound.CustomFiles ??= new(StringComparer.OrdinalIgnoreCase);
        c.Performance ??= new();
        c.Hotkeys ??= new();
        c.Ghost ??= new();
        c.StudioSilence ??= new();
        c.StudioSilence.Executables ??= [];
        c.Layout ??= new();
        c.Privacy ??= new();
        c.Widgets ??= new();
        c.Widgets.Notes ??= [];
        c.Widgets.Events ??= [];
        c.LaunchGroups ??= [];
        c.Recent ??= [];
        c.Favorites ??= [];

        if (c.Language is not ("es" or "en"))
        {
            c.Language = "es";
        }

        if (c.Spaces.Count == 0)
        {
            c.Spaces.Add(new OrbitSpace { Name = c.Language == "en" ? "Home" : "Inicio" });
        }
        if (c.Spaces.Count > MaxSpaces)
        {
            c.Spaces.RemoveRange(MaxSpaces, c.Spaces.Count - MaxSpaces);
        }
        if (c.Spaces.All(s => s.Hidden))
        {
            c.Spaces[0].Hidden = false;
        }

        var ids = new HashSet<string>();
        foreach (var s in c.Spaces)
        {
            s.Panels ??= [];
            s.DockItems ??= [];
            s.Id = Unique(ids, s.Id);
            s.Name = Text(s.Name, "Space", 48);
            if (s.Panels.Count > MaxPanelsPerSpace)
            {
                s.Panels.RemoveRange(MaxPanelsPerSpace, s.Panels.Count - MaxPanelsPerSpace);
            }
            foreach (var p in s.Panels)
            {
                p.Items ??= [];
                p.Id = Unique(ids, p.Id);
                p.Title = Text(p.Title, "Panel", 64);
                p.Width = Clamp(p.Width, 160, 4000, 360);
                p.Height = Clamp(p.Height, 72, 4000, 240);
                p.X = Clamp(p.X, -10000, 20000, 48);
                p.Y = Clamp(p.Y, -10000, 20000, 96);
                p.Opacity = Clamp(p.Opacity, 0.4, 1.0, 1.0);
                if (p.Accent is not null && !ColorUtil.TryParse(p.Accent, out _))
                {
                    p.Accent = null;
                }
                if (p.Items.Count > MaxItemsPerPanel)
                {
                    p.Items.RemoveRange(MaxItemsPerPanel, p.Items.Count - MaxItemsPerPanel);
                }
                foreach (var i in p.Items)
                {
                    SanitizeItem(i, ids);
                }
            }
            foreach (var i in s.DockItems)
            {
                SanitizeItem(i, ids);
            }
        }
        foreach (var i in c.Dock.Items)
        {
            SanitizeItem(i, ids);
        }

        if (c.ActiveSpaceId is null || c.Spaces.All(s => s.Id != c.ActiveSpaceId))
        {
            c.ActiveSpaceId = c.Spaces.First(s => !s.Hidden).Id;
        }

        var a = c.Appearance;
        a.Relief = Clamp(a.Relief, 0, 1, 0.6);
        a.Shadow = Clamp(a.Shadow, 0, 1, 0.6);
        a.Lighting = Clamp(a.Lighting, 0, 1, 0.5);
        a.SurfaceOpacity = Clamp(a.SurfaceOpacity, 0.55, 1, 0.86);
        a.Blur = Clamp(a.Blur, 0, 1, 0.5);
        a.CornerRadius = Clamp(a.CornerRadius, 0, 28, 14);
        a.Intensity = Clamp(a.Intensity, 0, 1, 0.5);
        a.IconSize = Clamp(a.IconSize, 20, 96, 36);
        a.IconSpacing = Clamp(a.IconSpacing, 2, 40, 10);
        a.AnimationSpeed = Clamp(a.AnimationSpeed, 0.25, 2.5, 1);
        a.TextScale = Clamp(a.TextScale, 0.85, 1.6, 1);
        a.ThemeId = string.IsNullOrWhiteSpace(a.ThemeId) ? "orbital-titanium" : a.ThemeId.Trim();
        a.FontFamily = Text(a.FontFamily, "Segoe UI Variable Text, Segoe UI", 120);
        if (a.AccentOverride is not null && !ColorUtil.TryParse(a.AccentOverride, out _))
        {
            a.AccentOverride = null;
        }

        var d = c.Dock;
        d.IconSize = Clamp(d.IconSize, 24, 80, 40);
        d.Opacity = Clamp(d.Opacity, 0.5, 1, 0.92);
        if (d.IconStyle is not ("windows" or "orbit" or "mixed"))
        {
            d.IconStyle = "windows";
        }

        var snd = c.Sound;
        snd.MasterVolume = Clamp(snd.MasterVolume, 0, 1, 0.55);
        snd.HoverMinIntervalMs = (int)Clamp(snd.HoverMinIntervalMs, 40, 2000, 140);
        snd.Collection = Text(snd.Collection, "hybrid", 40).ToLowerInvariant();
        foreach (var e in snd.Events.Values)
        {
            e.Volume = Clamp(e.Volume, 0, 1, 1);
        }

        var l = c.Layout;
        l.GridSize = Clamp(l.GridSize, 4, 64, 16);
        l.MagnetThreshold = Clamp(l.MagnetThreshold, 0, 48, 10);
        l.Margin = Clamp(l.Margin, 0, 200, 24);

        c.Privacy.RecentHistoryLimit = (int)Clamp(c.Privacy.RecentHistoryLimit, 0, 200, 30);
        if (!c.Privacy.RecentHistoryEnabled)
        {
            c.Recent.Clear();
        }
        else if (c.Recent.Count > c.Privacy.RecentHistoryLimit)
        {
            c.Recent.RemoveRange(c.Privacy.RecentHistoryLimit, c.Recent.Count - c.Privacy.RecentHistoryLimit);
        }

        foreach (var g in c.LaunchGroups)
        {
            g.Steps ??= [];
            g.Name = Text(g.Name, "Launch group", 64);
            foreach (var st in g.Steps)
            {
                st.DelayMs = (int)Clamp(st.DelayMs, 0, 60000, 0);
            }
        }
    }

    private static void SanitizeItem(OrbitItem i, HashSet<string> ids)
    {
        i.Id = Unique(ids, i.Id);
        i.DisplayName = Text(i.DisplayName, "Item", 128);
        i.Target ??= string.Empty;
        if (i.Target.Length > 2048)
        {
            i.Target = i.Target[..2048];
        }
        if (i.Arguments is { Length: > 1024 })
        {
            i.Arguments = i.Arguments[..1024];
        }
        i.UseCount = Math.Max(0, i.UseCount);
    }

    private static string Unique(HashSet<string> ids, string? id)
    {
        if (string.IsNullOrWhiteSpace(id) || id.Length > 64 || !ids.Add(id))
        {
            string fresh;
            do { fresh = NewId.Create(); } while (!ids.Add(fresh));
            return fresh;
        }
        return id;
    }

    private static string Text(string? value, string fallback, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }
        var t = new string(value.Where(ch => !char.IsControl(ch)).ToArray()).Trim();
        if (t.Length == 0)
        {
            return fallback;
        }
        return t.Length > max ? t[..max] : t;
    }

    internal static double Clamp(double v, double min, double max, double fallback)
    {
        if (double.IsNaN(v) || double.IsInfinity(v))
        {
            return fallback;
        }
        return Math.Clamp(v, min, max);
    }
}
