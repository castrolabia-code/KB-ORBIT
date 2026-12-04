using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Security;
using Orbit.Core.Services;
using Orbit.Core.Themes;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

public sealed partial class StudioWindow
{
    // ------------------------------------------------------------------ appearance

    private void BuildAppearance(StackPanel p)
    {
        var a = _host.Config.Appearance;
        p.Children.Add(Heading(Loc.T("studio.themes")));
        var wrap = new WrapPanel();
        foreach (var t in _host.Themes.Ordered())
        {
            wrap.Children.Add(ThemeCard(t, a.ThemeId == t.Id, () =>
            {
                Change(() => a.ThemeId = t.Id);
                _host.Sound.Play(SoundEvents.ThemeChange);
                Show("appearance");
            }));
        }
        p.Children.Add(wrap);

        var issues = ThemeValidator.CheckContrast(_host.Themes.Get(a.ThemeId), a.SurfaceOpacity, a.AccentOverride);
        if (issues.Count > 0)
        {
            p.Children.Add(Banner(Loc.T("studio.contrastWarning", string.Join(", ", issues.Select(i => $"{i.Foreground}/{i.Background} {i.Ratio:0.0}:1 (≥{i.Required}:1)"))), "Orbit.Brush.Warning", Glyphs.Warning));
        }

        var themeActions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        themeActions.Children.Add(UiFactory.Button(Loc.T("studio.saveTheme"), SaveAsTheme, "", Glyphs.Save));
        var imp = UiFactory.Button(Loc.T("studio.importTheme"), ImportTheme, "Orbit.Button.Ghost", Glyphs.Add);
        imp.Margin = new Thickness(8, 0, 0, 0);
        themeActions.Children.Add(imp);
        var exp = UiFactory.Button(Loc.T("studio.exportTheme"), ExportTheme, "Orbit.Button.Ghost", Glyphs.Forward);
        exp.Margin = new Thickness(8, 0, 0, 0);
        themeActions.Children.Add(exp);
        p.Children.Add(themeActions);

        p.Children.Add(Heading(Loc.T("studio.material")));
        p.Children.Add(Row(Loc.T("studio.depth"), UiFactory.Segment([(DepthLevel.Low, Loc.T("depth.Low")), (DepthLevel.Medium, Loc.T("depth.Medium")), (DepthLevel.High, Loc.T("depth.High"))], a.Depth, v => Change(() => a.Depth = v)), Loc.T("studio.depthDesc")));
        p.Children.Add(SliderRow(Loc.T("studio.relief"), 0, 1, a.Relief, v => Change(() => a.Relief = v), Pct));
        p.Children.Add(SliderRow(Loc.T("studio.shadow"), 0, 1, a.Shadow, v => Change(() => a.Shadow = v), Pct));
        p.Children.Add(SliderRow(Loc.T("studio.lighting"), 0, 1, a.Lighting, v => Change(() => a.Lighting = v), Pct));
        p.Children.Add(SliderRow(Loc.T("studio.opacity"), 0.55, 1, a.SurfaceOpacity, v => Change(() => a.SurfaceOpacity = v), Pct, Loc.T("studio.opacityDesc")));
        p.Children.Add(SliderRow(Loc.T("studio.blur"), 0, 1, a.Blur, v => Change(() => a.Blur = v), Pct, Loc.T("studio.blurDesc")));
        p.Children.Add(SliderRow(Loc.T("studio.radius"), 0, 28, a.CornerRadius, v => Change(() => a.CornerRadius = Math.Round(v)), v => $"{v:0} px", null, 1));

        p.Children.Add(Heading(Loc.T("studio.accent")));
        var swatches = new WrapPanel();
        foreach (var hex in new string?[] { null, "#79C9F2", "#5AA8E0", "#A9B6C3", "#6FD3A6", "#E3A447", "#F07C7C", "#A99BF2", "#EAF2F7" })
        {
            var h = hex;
            var color = hex is null ? (Color)Application.Current.FindResource("Orbit.Color.Accent") : ThemeManager.ToColor(hex);
            var sw = new Button { Width = 34, Height = 34, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(0), ToolTip = hex ?? Loc.T("studio.accentTheme"), Style = UiFactory.S("Orbit.Button.Ghost") };
            var dot = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(color), BorderThickness = new Thickness(a.AccentOverride == hex ? 2.5 : 1) };
            dot.SetResourceReference(Border.BorderBrushProperty, a.AccentOverride == hex ? "Orbit.Brush.TextPrimary" : "Orbit.Brush.Border");
            if (hex is null) dot.Child = UiFactory.Glyph("", 10, "Orbit.Brush.AccentText");
            sw.Content = dot;
            System.Windows.Automation.AutomationProperties.SetName(sw, hex ?? Loc.T("studio.accentTheme"));
            sw.Click += (_, _) => { Change(() => a.AccentOverride = h); Show("appearance"); };
            swatches.Children.Add(sw);
        }
        p.Children.Add(swatches);
        var custom = new TextBox { Width = 140, Text = a.AccentOverride ?? "#", HorizontalAlignment = HorizontalAlignment.Left };
        custom.LostKeyboardFocus += (_, _) =>
        {
            if (ColorUtil.TryParse(custom.Text, out var rgb)) { Change(() => a.AccentOverride = rgb.ToString()); Show("appearance"); }
        };
        p.Children.Add(Row(Loc.T("studio.accentCustom"), custom, Loc.T("studio.accentCustomDesc")));

        p.Children.Add(Heading(Loc.T("studio.iconsText")));
        p.Children.Add(SliderRow(Loc.T("studio.iconSize"), 20, 72, a.IconSize, v => Change(() => a.IconSize = Math.Round(v), appearance: true, spaces: true), v => $"{v:0} px", null, 1));
        p.Children.Add(SliderRow(Loc.T("studio.iconSpacing"), 2, 32, a.IconSpacing, v => Change(() => a.IconSpacing = Math.Round(v), appearance: true, spaces: true), v => $"{v:0} px", null, 1));
        var fonts = new ComboBox { Width = 300 };
        foreach (var f in new[] { "Segoe UI Variable Text, Segoe UI", "Segoe UI", "Bahnschrift", "Calibri", "Arial" })
        {
            fonts.Items.Add(new ComboBoxItem { Content = f.Split(',')[0], Tag = f, FontFamily = new FontFamily(f), IsSelected = a.FontFamily == f });
        }
        fonts.SelectionChanged += (_, _) => { if (fonts.SelectedItem is ComboBoxItem ci) Change(() => a.FontFamily = (string)ci.Tag); };
        p.Children.Add(Row(Loc.T("studio.font"), fonts));

        p.Children.Add(Heading(Loc.T("studio.motion")));
        p.Children.Add(SliderRow(Loc.T("studio.animSpeed"), 0.5, 2, 1 / a.AnimationSpeed, v => Change(() => a.AnimationSpeed = 1 / v), v => $"{v:0.0}×", Loc.T("studio.animSpeedDesc")));
        p.Children.Add(Toggle(Loc.T("studio.reducedMotion"), a.ReducedMotion, v => Change(() => a.ReducedMotion = v)));

        p.Children.Add(Heading(Loc.T("studio.tabs")));
        p.Children.Add(Row(Loc.T("studio.tabPlacement"), UiFactory.Segment([(TabPlacement.Top, Loc.T("placement.Top")), (TabPlacement.Left, Loc.T("placement.Left")), (TabPlacement.Right, Loc.T("placement.Right"))], a.TabPlacement, v => Change(() => a.TabPlacement = v, appearance: true, dock: true))));
    }

    private FrameworkElement ThemeCard(ThemeDefinition t, bool selected, Action onClick)
    {
        var b = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), Padding = new Thickness(6), Margin = new Thickness(0, 0, 10, 10), Width = 228 };
        var sp = new StackPanel();
        var thumbPath = Path.Combine(AppContext.BaseDirectory, "Wallpapers", "thumb-" + Path.GetFileNameWithoutExtension(t.Wallpaper) + ".jpg");
        var imgHost = new Grid { Height = 118 };
        var frame = new Border { CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(selected ? 2 : 1), ClipToBounds = true };
        frame.SetResourceReference(Border.BorderBrushProperty, selected ? "Orbit.Brush.Accent" : "Orbit.Brush.Border");
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 440;
            bmp.UriSource = new Uri(thumbPath);
            bmp.EndInit();
            bmp.Freeze();
            frame.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException)
        {
            frame.Background = new SolidColorBrush(ThemeManager.ToColor(t.Colors["Background"]));
        }
        // Miniature of the theme's materials: a panel and a dock drawn with the theme's own colours.
        var mini = new Grid { Margin = new Thickness(14) };
        var panel = new Border { Width = 84, Height = 54, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Background = new SolidColorBrush(ThemeManager.WithAlpha(ThemeManager.ToColor(t.Colors["Surface"]), 0.9)), BorderBrush = new SolidColorBrush(ThemeManager.ToColor(t.Colors["Border"])) };
        var line = new Border { Height = 3, Width = 34, Margin = new Thickness(8, 9, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(ThemeManager.ToColor(t.Colors["TextPrimary"])) };
        var acc = new Border { Height = 10, Width = 10, Margin = new Thickness(8, 0, 0, 10), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(ThemeManager.ToColor(t.Colors["Accent"])) };
        panel.Child = new Grid { Children = { line, acc } };
        mini.Children.Add(panel);
        var dock = new Border { Width = 92, Height = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(ThemeManager.WithAlpha(ThemeManager.ToColor(t.Colors["SurfaceRaised"]), 0.92)), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(ThemeManager.ToColor(t.Colors["Border"])) };
        mini.Children.Add(dock);
        frame.Child = mini;
        imgHost.Children.Add(frame);
        sp.Children.Add(imgHost);
        var name = new DockPanel { Margin = new Thickness(2, 8, 2, 0) };
        if (selected)
        {
            var check = UiFactory.Glyph(Glyphs.Check, 12, "Orbit.Brush.Accent");
            DockPanel.SetDock(check, Dock.Right);
            name.Children.Add(check);
        }
        name.Children.Add(UiFactory.Text(t.Name, "Orbit.Text.Subtitle", 13.5));
        sp.Children.Add(name);
        var desc = UiFactory.Text(Loc.Has("theme." + t.Id) ? Loc.T("theme." + t.Id) : t.Description ?? string.Empty, "Orbit.Text.Caption");
        desc.Margin = new Thickness(2, 2, 2, 0);
        desc.Height = 30;
        desc.TextTrimming = TextTrimming.CharacterEllipsis;
        sp.Children.Add(desc);
        b.Content = sp;
        b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        System.Windows.Automation.AutomationProperties.SetName(b, t.Name);
        b.Click += (_, _) => onClick();
        return b;
    }

    private void SaveAsTheme()
    {
        var name = OrbitDialog.Prompt(Loc.T("studio.saveTheme"), Loc.T("studio.saveThemeBody"), _host.Themes.Current.Name + " — " + Loc.T("studio.custom"));
        if (string.IsNullOrWhiteSpace(name)) return;
        var src = _host.Themes.Get(_host.Config.Appearance.ThemeId);
        var t = new ThemeDefinition
        {
            Id = "user-" + NewId.Create(),
            Name = name,
            Description = Loc.T("studio.customDesc", src.Name),
            IsLight = src.IsLight,
            Wallpaper = src.Wallpaper,
            DefaultDepth = _host.Config.Appearance.Depth,
            Colors = new Dictionary<string, string>(src.Colors, StringComparer.OrdinalIgnoreCase),
            Material = new Dictionary<string, double>(src.Material, StringComparer.OrdinalIgnoreCase),
        };
        if (_host.Config.Appearance.AccentOverride is { } acc) t.Colors["Accent"] = acc;
        AtomicFile.WriteAllText(Path.Combine(_host.Paths.ThemesDir, t.Id + ".json"), JsonSerializer.Serialize(t, OrbitJson.Options), keepBackup: false);
        _host.Themes.LoadFrom(_host.Paths.ThemesDir);
        Change(() => { _host.Config.Appearance.ThemeId = t.Id; _host.Config.Appearance.AccentOverride = null; });
        _host.Sound.Play(SoundEvents.Save);
        Show("appearance");
    }

    private void ExportTheme()
    {
        var t = _host.Themes.Get(_host.Config.Appearance.ThemeId);
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = t.Id + ".orbittheme.json", Filter = "ORBIT theme|*.json" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(t, OrbitJson.Options));
        _host.Sound.Play(SoundEvents.Save);
    }

    /// <summary>Themes are pure data: they are parsed, validated (all tokens present, valid colours) and copied; nothing in them is executed.</summary>
    private void ImportTheme()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ORBIT theme|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if (new FileInfo(dlg.FileName).Length > 256 * 1024) throw new InvalidDataException("too large");
            var t = JsonSerializer.Deserialize<ThemeDefinition>(File.ReadAllText(dlg.FileName), OrbitJson.Options) ?? throw new InvalidDataException("empty");
            if (ThemeValidator.MissingTokens(t).Count > 0 || string.IsNullOrWhiteSpace(t.Name)) throw new InvalidDataException("tokens");
            t.Id = "user-" + NewId.Create();
            // Wallpaper references in imported themes are restricted to built-in files.
            if (!File.Exists(Path.Combine(AppContext.BaseDirectory, "Wallpapers", Path.GetFileName(t.Wallpaper)))) t.Wallpaper = "orbital-titanium.jpg";
            t.Wallpaper = Path.GetFileName(t.Wallpaper);
            AtomicFile.WriteAllText(Path.Combine(_host.Paths.ThemesDir, t.Id + ".json"), JsonSerializer.Serialize(t, OrbitJson.Options), keepBackup: false);
            _host.Themes.LoadFrom(_host.Paths.ThemesDir);
            _host.Sound.Play(SoundEvents.Confirm);
            Show("appearance");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
        {
            _host.Sound.Play(SoundEvents.Error);
            OrbitDialog.Info(Loc.T("studio.importTheme"), Loc.T("studio.importInvalid"));
        }
    }

    // ------------------------------------------------------------------ spaces

    private void BuildSpaces(StackPanel p)
    {
        var spaces = _host.Config.Spaces;
        var monitors = MonitorService.GetMonitors();
        for (var i = 0; i < spaces.Count; i++)
        {
            var s = spaces[i];
            var idx = i;
            var card = new StackPanel();
            var head = new DockPanel();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            actions.Children.Add(UiFactory.IconButton(Glyphs.Back, Loc.T("space.moveLeft"), () => { if (idx > 0) Change(() => { spaces.RemoveAt(idx); spaces.Insert(idx - 1, s); }, false, false, false, true); Show("spaces"); }));
            actions.Children.Add(UiFactory.IconButton(Glyphs.Forward, Loc.T("space.moveRight"), () => { if (idx < spaces.Count - 1) Change(() => { spaces.RemoveAt(idx); spaces.Insert(idx + 1, s); }, false, false, false, true); Show("spaces"); }));
            actions.Children.Add(UiFactory.IconButton(Glyphs.Copy, Loc.T("space.duplicate"), () => { Change(() => spaces.Insert(idx + 1, s.Duplicate(s.Name + " 2")), false, false, false, true); Show("spaces"); }));
            actions.Children.Add(UiFactory.IconButton(Glyphs.Forward == "" ? "" : "", Loc.T("space.export"), () => ExportSpace(s)));
            actions.Children.Add(UiFactory.IconButton(Glyphs.Delete, Loc.T("space.delete"), () =>
            {
                if (spaces.Count <= 1) return;
                if (!OrbitDialog.Confirm(Loc.T("space.deleteTitle"), Loc.T("space.deleteBody", s.Name, s.Panels.Count), Loc.T("space.delete"), danger: true)) return;
                Change(() => spaces.Remove(s), true, false, true, true);
                Show("spaces");
            }));
            DockPanel.SetDock(actions, Dock.Right);
            head.Children.Add(actions);
            var g = UiFactory.Glyph(s.Glyph, 16, "Orbit.Brush.Accent");
            g.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(g, Dock.Left);
            head.Children.Add(g);
            var name = new TextBox { Text = s.Name, Width = 240, HorizontalAlignment = HorizontalAlignment.Left };
            System.Windows.Automation.AutomationProperties.SetName(name, Loc.T("space.rename"));
            name.LostKeyboardFocus += (_, _) => { if (!string.IsNullOrWhiteSpace(name.Text) && name.Text != s.Name) Change(() => s.Name = name.Text.Trim(), false, false, false, true); };
            head.Children.Add(name);
            card.Children.Add(head);

            var opts = new WrapPanel { Margin = new Thickness(34, 10, 0, 0) };
            var hidden = Toggle(Loc.T("space.visible"), !s.Hidden, v => Change(() => s.Hidden = !v, false, false, false, true));
            hidden.Margin = new Thickness(0, 0, 24, 0);
            opts.Children.Add(hidden);
            var dock = Toggle(Loc.T("space.globalDock"), s.UseGlobalDock, v => Change(() => s.UseGlobalDock = v, false, false, true));
            dock.Margin = new Thickness(0, 0, 24, 0);
            opts.Children.Add(dock);
            card.Children.Add(opts);

            var combos = new WrapPanel { Margin = new Thickness(34, 8, 0, 0) };
            var theme = new ComboBox { Width = 190, Margin = new Thickness(0, 0, 10, 0), ToolTip = Loc.T("space.theme") };
            theme.Items.Add(new ComboBoxItem { Content = Loc.T("space.themeGlobal"), Tag = null, IsSelected = s.ThemeId is null });
            foreach (var t in _host.Themes.Ordered()) theme.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t.Id, IsSelected = s.ThemeId == t.Id });
            theme.SelectionChanged += (_, _) => { if (theme.SelectedItem is ComboBoxItem ci) Change(() => { s.ThemeId = (string?)ci.Tag; s.Wallpaper = null; }); };
            combos.Children.Add(theme);
            var perf = new ComboBox { Width = 170, Margin = new Thickness(0, 0, 10, 0), ToolTip = Loc.T("space.performance") };
            perf.Items.Add(new ComboBoxItem { Content = Loc.T("space.perfGlobal"), Tag = null, IsSelected = s.Performance is null });
            foreach (var m in Enum.GetValues<PerformanceMode>()) perf.Items.Add(new ComboBoxItem { Content = Loc.T("perf." + m), Tag = m, IsSelected = s.Performance == m });
            perf.SelectionChanged += (_, _) => { if (perf.SelectedItem is ComboBoxItem ci) Change(() => s.Performance = (PerformanceMode?)ci.Tag); };
            combos.Children.Add(perf);
            if (monitors.Count > 1)
            {
                var mon = new ComboBox { Width = 190, ToolTip = Loc.T("space.monitor") };
                mon.Items.Add(new ComboBoxItem { Content = Loc.T("space.monitorPrimary"), Tag = null, IsSelected = s.PreferredMonitor is null });
                foreach (var m in monitors.Where(m => !m.IsPrimary)) mon.Items.Add(new ComboBoxItem { Content = $"{m.DeviceName.TrimStart('\\', '.')} ({m.BoundsPx.Width}×{m.BoundsPx.Height})", Tag = m.DeviceName, IsSelected = s.PreferredMonitor == m.DeviceName });
                mon.SelectionChanged += (_, _) => { if (mon.SelectedItem is ComboBoxItem ci) { Change(() => s.PreferredMonitor = (string?)ci.Tag, false, false, false, true); App.Instance.RebuildDesktops(); } };
                combos.Children.Add(mon);
            }
            card.Children.Add(combos);

            var glyphs = new WrapPanel { Margin = new Thickness(34, 8, 0, 0) };
            foreach (var gl in new[] { "", "", "", "", "", "", "", "", "", "", "", "", "", "", "" })
            {
                var gg = gl;
                var gb = UiFactory.IconButton(gl, Loc.T("space.icon"), () => { Change(() => s.Glyph = gg, false, false, false, true); Show("spaces"); }, 30);
                if (gl == s.Glyph) gb.SetResourceReference(BackgroundProperty, "Orbit.Brush.Selected");
                glyphs.Children.Add(gb);
            }
            card.Children.Add(glyphs);

            var c = UiFactory.Card(card, new Thickness(16, 14, 12, 14));
            c.Margin = new Thickness(0, 0, 0, 12);
            p.Children.Add(c);
        }
        var bar = new WrapPanel();
        bar.Children.Add(UiFactory.Button(Loc.T("space.new"), () =>
        {
            Change(() => spaces.Add(new OrbitSpace { Name = Loc.T("space.defaultName") }), false, false, false, true);
            Show("spaces");
        }, "Orbit.Button.Accent", Glyphs.Add));
        var imp = UiFactory.Button(Loc.T("space.import"), ImportSpace, "Orbit.Button.Ghost", Glyphs.Add);
        imp.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(imp);
        p.Children.Add(bar);
        p.Children.Add(Banner(Loc.T("space.virtualDesktopNote"), "Orbit.Brush.Border", Glyphs.Info));
    }

    private void ExportSpace(OrbitSpace s)
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = s.Name + ".orbitspace.json", Filter = "ORBIT space|*.json" };
        if (dlg.ShowDialog() != true) return;
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(s, OrbitJson.Options));
        _host.Sound.Play(SoundEvents.Save);
    }

    private void ImportSpace()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ORBIT space|*.json" };
        if (dlg.ShowDialog() != true) return;
        try
        {
            if (new FileInfo(dlg.FileName).Length > SafeImport.MaxImportBytes) throw new InvalidDataException();
            var s = JsonSerializer.Deserialize<OrbitSpace>(File.ReadAllText(dlg.FileName), OrbitJson.Options) ?? throw new InvalidDataException();
            var copy = s.Duplicate(s.Name);
            // Imported references are never trusted automatically.
            foreach (var i in copy.Panels.SelectMany(x => x.Items).Concat(copy.DockItems)) i.TrustedByUser = false;
            copy.PreferredMonitor = null;
            Change(() => _host.Config.Spaces.Add(copy), false, false, false, true);
            Show("spaces");
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException)
        {
            _host.Sound.Play(SoundEvents.Error);
            OrbitDialog.Info(Loc.T("space.import"), Loc.T("studio.importInvalid"));
        }
    }

    // ------------------------------------------------------------------ dock

    private void BuildDock(StackPanel p)
    {
        var d = _host.Config.Dock;
        p.Children.Add(Toggle(Loc.T("dock.enabled"), d.Enabled, v => Change(() => d.Enabled = v, false, false, true)));
        p.Children.Add(Row(Loc.T("dock.position"), UiFactory.Segment([(Edge.Bottom, Loc.T("edge.Bottom")), (Edge.Top, Loc.T("edge.Top")), (Edge.Left, Loc.T("edge.Left")), (Edge.Right, Loc.T("edge.Right"))], d.Position, v => Change(() => d.Position = v, false, false, true))));
        p.Children.Add(Row(Loc.T("dock.alignment"), UiFactory.Segment([(DockAlignment.Start, Loc.T("align.Start")), (DockAlignment.Center, Loc.T("align.Center")), (DockAlignment.End, Loc.T("align.End"))], d.Alignment, v => Change(() => d.Alignment = v, false, false, true))));
        p.Children.Add(Toggle(Loc.T("dock.autohide"), d.AutoHide, v => Change(() => d.AutoHide = v, false, false, true)));
        p.Children.Add(SliderRow(Loc.T("dock.size"), 24, 72, d.IconSize, v => Change(() => d.IconSize = Math.Round(v), false, false, true), v => $"{v:0} px", null, 1));
        p.Children.Add(SliderRow(Loc.T("dock.opacity"), 0.5, 1, d.Opacity, v => Change(() => d.Opacity = v, false, false, true), Pct));
        p.Children.Add(Row(Loc.T("dock.iconStyle"), UiFactory.Segment([("windows", Loc.T("iconStyle.windows")), ("orbit", Loc.T("iconStyle.orbit")), ("mixed", Loc.T("iconStyle.mixed"))], d.IconStyle, v => Change(() => d.IconStyle = v, false, false, true, true)), Loc.T("dock.iconStyleDesc")));
        p.Children.Add(Heading(Loc.T("dock.items")));
        foreach (var item in d.Items.ToList())
        {
            var it = item;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var del = UiFactory.IconButton(Glyphs.Delete, Loc.T("dock.remove"), () => { Change(() => d.Items.Remove(it), false, false, true); Show("dock"); });
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            row.Children.Add(UiFactory.Text(it.DisplayName + "   ·   " + it.Target, "Orbit.Text.Secondary"));
            p.Children.Add(row);
        }
        var add = UiFactory.Button(Loc.T("dock.add"), () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, DereferenceLinks = false };
            if (dlg.ShowDialog() != true) return;
            Change(() => { foreach (var f in dlg.FileNames) d.Items.Add(ShellLauncher.ItemFromTarget(f)); }, false, false, true);
            Show("dock");
        }, "", Glyphs.Add);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        add.Margin = new Thickness(0, 8, 0, 0);
        p.Children.Add(add);
        p.Children.Add(Banner(Loc.T("dock.coexist"), "Orbit.Brush.Border", Glyphs.Info));
    }

    // ------------------------------------------------------------------ layout

    private void BuildLayout(StackPanel p)
    {
        var l = _host.Config.Layout;
        p.Children.Add(Toggle(Loc.T("layout.snap"), l.SnapToGrid, v => Change(() => l.SnapToGrid = v, false)));
        p.Children.Add(SliderRow(Loc.T("layout.grid"), 4, 48, l.GridSize, v => Change(() => l.GridSize = Math.Round(v), false), v => $"{v:0} px", null, 1));
        p.Children.Add(Toggle(Loc.T("layout.magnetic"), l.Magnetic, v => Change(() => l.Magnetic = v, false)));
        p.Children.Add(SliderRow(Loc.T("layout.threshold"), 0, 40, l.MagnetThreshold, v => Change(() => l.MagnetThreshold = Math.Round(v), false), v => $"{v:0} px", null, 1));
        p.Children.Add(SliderRow(Loc.T("layout.margin"), 0, 96, l.Margin, v => Change(() => l.Margin = Math.Round(v), false), v => $"{v:0} px", null, 1));
        p.Children.Add(Toggle(Loc.T("layout.overlap"), l.PreventOverlap, v => Change(() => l.PreventOverlap = v, false)));
        p.Children.Add(Toggle(Loc.T("layout.lock"), l.LayoutLocked, v => Change(() => l.LayoutLocked = v, false, false, false, true)));
        p.Children.Add(Banner(Loc.T("layout.tip"), "Orbit.Brush.Border", Glyphs.Info));
    }

    // ------------------------------------------------------------------ widgets

    private void BuildWidgets(StackPanel p)
    {
        var w = _host.Config.Widgets;
        p.Children.Add(Toggle(Loc.T("widgets.calendar"), w.ShowCalendar, v => Change(() => w.ShowCalendar = v, false)));
        p.Children.Add(Toggle(Loc.T("widgets.system"), w.ShowSystemMonitor, v => Change(() => w.ShowSystemMonitor = v, false)));
        p.Children.Add(Toggle(Loc.T("widgets.notes"), w.ShowNotes, v => Change(() => w.ShowNotes = v, false)));
        p.Children.Add(Toggle(Loc.T("widgets.recent"), w.ShowRecent, v => Change(() => w.ShowRecent = v, false)));
        p.Children.Add(Heading(Loc.T("widgets.clock")));
        p.Children.Add(Toggle(Loc.T("widgets.clock24"), w.Clock24h, v => Change(() => w.Clock24h = v, false)));
        p.Children.Add(Toggle(Loc.T("widgets.analog"), w.ClockAnalog, v => Change(() => w.ClockAnalog = v, false)));
        p.Children.Add(Heading(Loc.T("widgets.unavailable")));
        p.Children.Add(Banner(Loc.T("widgets.pendingNote"), "Orbit.Brush.Border", Glyphs.Info));
        var open = UiFactory.Button(Loc.T("widgets.open"), () => App.Instance.OpenWidgets(), "", Glyphs.Widgets);
        open.HorizontalAlignment = HorizontalAlignment.Left;
        open.Margin = new Thickness(0, 10, 0, 0);
        p.Children.Add(open);
    }

    // ------------------------------------------------------------------ sound

    private void BuildSound(StackPanel p)
    {
        var s = _host.Config.Sound;
        p.Children.Add(Toggle(Loc.T("sound.enabled"), s.Enabled, v => Change(() => s.Enabled = v, false, true)));
        p.Children.Add(SliderRow(Loc.T("sound.master"), 0, 1, s.MasterVolume, v => Change(() => s.MasterVolume = v, false, true), Pct));
        p.Children.Add(Toggle(Loc.T("sound.hover"), s.HoverEnabled, v => Change(() => s.HoverEnabled = v, false, true)));
        p.Children.Add(Heading(Loc.T("sound.collections")));
        var wrap = new WrapPanel();
        foreach (var c in SoundEvents.Collections)
        {
            var col = c;
            var b = new Button { Style = UiFactory.S(s.Collection == c ? "Orbit.Button.Accent" : "Orbit.ButtonBase"), Margin = new Thickness(0, 0, 8, 8), Width = 140, Height = 64 };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = Loc.T("collection." + c), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = Loc.T("collection." + c + ".desc"), FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Opacity = 0.8 });
            b.Content = sp;
            b.Click += (_, _) =>
            {
                Change(() => s.Collection = col, false, true);
                _host.Sound.Play(SoundEvents.PanelOpen, force: true);
                Show("sound");
            };
            wrap.Children.Add(b);
        }
        p.Children.Add(wrap);

        p.Children.Add(Heading(Loc.T("sound.events")));
        foreach (var ev in SoundEvents.All)
        {
            var e = ev;
            if (!s.Events.TryGetValue(e, out var setting))
            {
                setting = new SoundEventSetting();
                s.Events[e] = setting;
            }
            var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
            var play = UiFactory.IconButton(Glyphs.Play, Loc.T("sound.preview"), () => _host.Sound.Play(e, force: true));
            DockPanel.SetDock(play, Dock.Right);
            row.Children.Add(play);
            var importBtn = UiFactory.IconButton("", Loc.T("sound.import"), () => ImportWav(e));
            DockPanel.SetDock(importBtn, Dock.Right);
            row.Children.Add(importBtn);
            var vol = new Slider { Width = 160, Minimum = 0, Maximum = 1, Value = setting.Volume, Margin = new Thickness(8, 0, 8, 0) };
            System.Windows.Automation.AutomationProperties.SetName(vol, Loc.T("sound.ev." + e));
            vol.ValueChanged += (_, a) => Change(() => setting.Volume = a.NewValue, false, true);
            DockPanel.SetDock(vol, Dock.Right);
            row.Children.Add(vol);
            var tg = Toggle(Loc.T("sound.ev." + e) + (s.CustomFiles.ContainsKey(e) ? "  ·  " + Loc.T("sound.customTag") : ""), setting.Enabled, v => Change(() => setting.Enabled = v, false, true));
            row.Children.Add(tg);
            p.Children.Add(row);
        }
        var bar = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
        bar.Children.Add(UiFactory.Button(Loc.T("sound.export"), ExportSound, "", Glyphs.Forward));
        var clear = UiFactory.Button(Loc.T("sound.clearCustom"), () => { Change(() => s.CustomFiles.Clear(), false, true); Show("sound"); }, "Orbit.Button.Ghost", Glyphs.Delete);
        clear.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(clear);
        p.Children.Add(bar);
        p.Children.Add(Banner(Loc.T("sound.note"), "Orbit.Brush.Border", Glyphs.Info));
    }

    /// <summary>Custom WAVs are validated (PCM, ≤ 4 MB) and copied into ORBIT's own folder before use.</summary>
    private void ImportWav(string ev)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "WAV (PCM)|*.wav" };
        if (dlg.ShowDialog() != true) return;
        var bytes = new FileInfo(dlg.FileName).Length <= SafeImport.MaxWavBytes ? File.ReadAllBytes(dlg.FileName) : [];
        if (!SafeImport.LooksLikePcmWav(bytes))
        {
            _host.Sound.Play(SoundEvents.Error);
            OrbitDialog.Info(Loc.T("sound.import"), Loc.T("sound.invalidWav"));
            return;
        }
        var dest = Path.Combine(_host.Paths.CustomSoundsDir, ev + ".wav");
        File.WriteAllBytes(dest, bytes);
        Change(() => { _host.Config.Sound.CustomFiles[ev] = dest; _host.Config.Sound.Collection = _host.Config.Sound.Collection; }, false, false);
        // Force a reload of the clip set.
        var current = _host.Config.Sound.Collection;
        _host.Config.Sound.Collection = "__reload";
        _host.ApplySound();
        _host.Config.Sound.Collection = current;
        _host.ApplySound();
        _host.Sound.Play(ev, force: true);
        Show("sound");
    }

    private void ExportSound()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = "orbit-sound.json", Filter = "JSON|*.json" };
        if (dlg.ShowDialog() != true) return;
        var copy = ConfigCloner.DeepClone(_host.Config.Sound);
        copy.CustomFiles.Clear(); // local paths are private and not portable
        File.WriteAllText(dlg.FileName, JsonSerializer.Serialize(copy, OrbitJson.Options));
        _host.Sound.Play(SoundEvents.Save);
    }

    // ------------------------------------------------------------------ performance

    private void BuildPerformance(StackPanel p)
    {
        var perf = _host.Config.Performance;
        p.Children.Add(Row(Loc.T("perf.mode"), UiFactory.Segment([(PerformanceMode.Eco, "ECO"), (PerformanceMode.Balanced, "BALANCED"), (PerformanceMode.Premium, "PREMIUM")], perf.Mode, v => { Change(() => perf.Mode = v); Show("performance"); })));
        p.Children.Add(Banner(Loc.T("perf.desc." + perf.Mode), "Orbit.Brush.Accent", Glyphs.Speed));
        p.Children.Add(Toggle(Loc.T("perf.auto"), perf.AutoAdapt, v => { Change(() => perf.AutoAdapt = v, false); App.Instance.ReapplyServices(); }));
        p.Children.Add(UiFactory.Text(Loc.T("perf.autoDesc"), "Orbit.Text.Caption"));
        if (_host.SafeMode) p.Children.Add(Banner(Loc.T("perf.safeMode"), "Orbit.Brush.Warning", Glyphs.Warning));

        p.Children.Add(Heading(Loc.T("perf.live")));
        using var proc = Process.GetCurrentProcess();
        proc.Refresh();
        var stats = new StackPanel();
        stats.Children.Add(UiFactory.Text(Loc.T("perf.ws", proc.WorkingSet64 / 1048576.0), "Orbit.Text"));
        stats.Children.Add(UiFactory.Text(Loc.T("perf.private", proc.PrivateMemorySize64 / 1048576.0), "Orbit.Text"));
        stats.Children.Add(UiFactory.Text(Loc.T("perf.managed", GC.GetTotalMemory(false) / 1048576.0), "Orbit.Text"));
        stats.Children.Add(UiFactory.Text(Loc.T("perf.uptime", (DateTime.Now - proc.StartTime).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)), "Orbit.Text.Caption"));
        stats.Children.Add(UiFactory.Text(Loc.T("perf.rendering", System.Windows.Media.RenderCapability.Tier >> 16), "Orbit.Text.Caption"));
        p.Children.Add(UiFactory.Card(stats));
        p.Children.Add(UiFactory.Text(Loc.T("perf.measureNote"), "Orbit.Text.Caption"));
    }

    // ------------------------------------------------------------------ studio silence

    private void BuildSilence(StackPanel p)
    {
        var s = _host.Config.StudioSilence;
        p.Children.Add(Toggle(Loc.T("silence.enabled"), s.Enabled, v => { Change(() => s.Enabled = v, false); App.Instance.ReapplyServices(); }));
        p.Children.Add(Banner(_host.StudioSilenceActive ? Loc.T("silence.active", _host.StudioSilence.ActiveProcess ?? "") : Loc.T("silence.idle"), _host.StudioSilenceActive ? "Orbit.Brush.Accent" : "Orbit.Brush.Border", Glyphs.Music));
        p.Children.Add(Heading(Loc.T("silence.list")));
        foreach (var exe in s.Executables.ToList())
        {
            var e = exe;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var del = UiFactory.IconButton(Glyphs.Delete, Loc.T("common.delete"), () => { Change(() => s.Executables.Remove(e), false); App.Instance.ReapplyServices(); Show("silence"); });
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            row.Children.Add(UiFactory.Text(e));
            p.Children.Add(row);
        }
        var add = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var box = new TextBox { Width = 260 };
        System.Windows.Automation.AutomationProperties.SetName(box, Loc.T("silence.add"));
        var btn = UiFactory.Button(Loc.T("silence.add"), () =>
        {
            var name = box.Text.Trim();
            if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars().Where(c => c != '*').ToArray()) >= 0) return;
            Change(() => s.Executables.Add(name), false);
            App.Instance.ReapplyServices();
            Show("silence");
        }, "", Glyphs.Add);
        btn.Margin = new Thickness(8, 0, 0, 0);
        var browse = UiFactory.Button(Loc.T("silence.browse"), () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "*.exe|*.exe" };
            if (dlg.ShowDialog() == true) box.Text = Path.GetFileName(dlg.FileName);
        }, "Orbit.Button.Ghost");
        browse.Margin = new Thickness(8, 0, 0, 0);
        add.Children.Add(box);
        add.Children.Add(btn);
        add.Children.Add(browse);
        p.Children.Add(add);
        p.Children.Add(Banner(Loc.T("silence.guarantee"), "Orbit.Brush.Border", Glyphs.Shield));
    }

    // ------------------------------------------------------------------ hotkeys

    private void BuildHotkeys(StackPanel p)
    {
        var h = _host.Config.Hotkeys;
        var map = new (string Key, Func<string> Get, Action<string> Set)[]
        {
            ("command", () => h.Command, v => h.Command = v), ("ghost", () => h.Ghost, v => h.Ghost = v),
            ("studio", () => h.Studio, v => h.Studio = v), ("widgets", () => h.Widgets, v => h.Widgets = v),
            ("next", () => h.NextSpace, v => h.NextSpace = v), ("prev", () => h.PreviousSpace, v => h.PreviousSpace = v),
            ("emergency", () => h.EmergencyExit, v => h.EmergencyExit = v),
        };
        var status = App.Instance.HotkeyStatus;
        foreach (var (key, get, set) in map)
        {
            var box = new TextBox { Text = get(), Width = 220, IsReadOnly = true, Cursor = Cursors.Hand, ToolTip = Loc.T("hotkeys.capture") };
            System.Windows.Automation.AutomationProperties.SetName(box, Loc.T("hotkeys." + key));
            box.PreviewKeyDown += (_, e) =>
            {
                e.Handled = true;
                var k = e.Key == Key.System ? e.SystemKey : e.Key;
                if (k is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.Tab) return;
                var parts = new List<string>();
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) parts.Add("Ctrl");
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) parts.Add("Alt");
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) parts.Add("Shift");
                if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) parts.Add("Win");
                parts.Add(k.ToString());
                var gesture = string.Join('+', parts);
                if (!HotkeyParser.TryParse(gesture, out HotkeyGesture _)) return;
                box.Text = gesture;
                Change(() => set(gesture), false);
                App.Instance.ReapplyServices();
                Show("hotkeys");
            };
            var ok = status.TryGetValue(key, out var registered) && registered;
            var row = Row(Loc.T("hotkeys." + key), box, ok ? null : Loc.T("hotkeys.notRegistered"));
            p.Children.Add(row);
        }
        var conflicts = HotkeyParser.FindConflicts(map.ToDictionary(m => Loc.T("hotkeys." + m.Key), m => m.Get()));
        foreach (var (a, b) in conflicts)
        {
            p.Children.Add(Banner(Loc.T("hotkeys.conflict", a, b), "Orbit.Brush.Warning", Glyphs.Warning));
        }
        p.Children.Add(Banner(Loc.T("hotkeys.local"), "Orbit.Brush.Border", Glyphs.Keyboard));
    }

    // ------------------------------------------------------------------ launch groups

    private void BuildLaunch(StackPanel p)
    {
        var groups = _host.Config.LaunchGroups;
        foreach (var g in groups.ToList())
        {
            var group = g;
            var sp = new StackPanel();
            var head = new DockPanel();
            var acts = new StackPanel { Orientation = Orientation.Horizontal };
            acts.Children.Add(UiFactory.Button(Loc.T("launch.run"), () => _ = _host.RunGroupAsync(group), "Orbit.Button.Accent", Glyphs.Play));
            var del = UiFactory.IconButton(Glyphs.Delete, Loc.T("common.delete"), () => { Change(() => groups.Remove(group), false, false, true); Show("launch"); });
            del.Margin = new Thickness(6, 0, 0, 0);
            acts.Children.Add(del);
            DockPanel.SetDock(acts, Dock.Right);
            head.Children.Add(acts);
            var name = new TextBox { Text = g.Name, Width = 260, HorizontalAlignment = HorizontalAlignment.Left };
            name.LostKeyboardFocus += (_, _) => { if (!string.IsNullOrWhiteSpace(name.Text)) Change(() => group.Name = name.Text.Trim(), false, false, true); };
            head.Children.Add(name);
            sp.Children.Add(head);
            var opts = new WrapPanel { Margin = new Thickness(0, 8, 0, 4) };
            var dup = Toggle(Loc.T("launch.noDuplicates"), g.PreventDuplicates, v => Change(() => group.PreventDuplicates = v, false));
            dup.Margin = new Thickness(0, 0, 24, 0);
            opts.Children.Add(dup);
            opts.Children.Add(Toggle(Loc.T("launch.confirm"), g.ConfirmBeforeLaunch, v => Change(() => group.ConfirmBeforeLaunch = v, false)));
            sp.Children.Add(opts);
            for (var i = 0; i < g.Steps.Count; i++)
            {
                var step = g.Steps[i];
                var row = new DockPanel { Margin = new Thickness(0, 3, 0, 3) };
                var rm = UiFactory.IconButton(Glyphs.Delete, Loc.T("common.delete"), () => { Change(() => group.Steps.Remove(step), false); Show("launch"); });
                DockPanel.SetDock(rm, Dock.Right);
                row.Children.Add(rm);
                var delay = new TextBox { Width = 80, Text = step.DelayMs.ToString(CultureInfo.InvariantCulture), ToolTip = Loc.T("launch.delay") };
                delay.LostKeyboardFocus += (_, _) => { if (int.TryParse(delay.Text, out var ms)) Change(() => step.DelayMs = Math.Clamp(ms, 0, 60000), false); };
                DockPanel.SetDock(delay, Dock.Right);
                row.Children.Add(delay);
                var args = new TextBox { Width = 150, Text = step.Arguments ?? string.Empty, ToolTip = Loc.T("launch.args"), Margin = new Thickness(0, 0, 8, 0) };
                args.LostKeyboardFocus += (_, _) =>
                {
                    var a = args.Text.Trim();
                    if (a.Length == 0) { Change(() => step.Arguments = null, false); return; }
                    if (!LaunchPolicy.ArgumentsAreSafe(a)) { args.Text = step.Arguments ?? ""; _host.ShowToast(Loc.T("launch.argsRejected")); return; }
                    Change(() => step.Arguments = a, false);
                };
                DockPanel.SetDock(args, Dock.Right);
                row.Children.Add(args);
                var n = new TextBlock { Text = $"{i + 1}.", Width = 24, Style = UiFactory.S("Orbit.Text.Secondary"), VerticalAlignment = VerticalAlignment.Center };
                DockPanel.SetDock(n, Dock.Left);
                row.Children.Add(n);
                row.Children.Add(new TextBlock { Text = SystemTools.IsKnown(step.Target) ? Loc.T("tool." + step.Target) : step.Target, Style = UiFactory.S("Orbit.Text"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
                sp.Children.Add(row);
            }
            var addStep = UiFactory.Button(Loc.T("launch.addStep"), () =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, DereferenceLinks = false };
                if (dlg.ShowDialog() != true) return;
                Change(() => { foreach (var f in dlg.FileNames) group.Steps.Add(new LaunchStep { Target = f, DelayMs = group.Steps.Count == 0 ? 0 : 1500 }); }, false);
                Show("launch");
            }, "Orbit.Button.Ghost", Glyphs.Add);
            addStep.HorizontalAlignment = HorizontalAlignment.Left;
            var addFolder = UiFactory.Button(Loc.T("launch.addFolder"), () =>
            {
                var dlg = new Microsoft.Win32.OpenFolderDialog();
                if (dlg.ShowDialog() != true) return;
                Change(() => group.Steps.Add(new LaunchStep { Target = dlg.FolderName, DelayMs = 500 }), false);
                Show("launch");
            }, "Orbit.Button.Ghost", Glyphs.Folder);
            var stepBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            stepBar.Children.Add(addStep);
            stepBar.Children.Add(addFolder);
            sp.Children.Add(stepBar);
            var card = UiFactory.Card(sp);
            card.Margin = new Thickness(0, 0, 0, 12);
            p.Children.Add(card);
        }
        var add = UiFactory.Button(Loc.T("launch.new"), () =>
        {
            Change(() => groups.Add(new LaunchGroup { Name = Loc.T("launch.defaultName") }), false, false, true);
            Show("launch");
        }, "Orbit.Button.Accent", Glyphs.Add);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        p.Children.Add(add);
        p.Children.Add(Banner(Loc.T("launch.safety"), "Orbit.Brush.Border", Glyphs.Shield));
    }
}
