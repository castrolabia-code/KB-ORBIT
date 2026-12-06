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

/// <summary>
/// ORBIT Studio: the visual editor and settings centre. Every change is previewed live on the real
/// desktop; Cancel restores the state captured when Studio opened; Undo/Redo walk a snapshot history.
/// </summary>
public sealed partial class StudioWindow : Window
{
    private readonly OrbitHost _host;
    private readonly ContentControl _content = new();
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _nav = new();
    private readonly UndoStack<OrbitConfig> _undo = new(ConfigCloner.Clone, 80);
    private OrbitConfig _baseline;
    private DateTime _lastPush = DateTime.MinValue;
    private string _section = "appearance";
    private Button _undoBtn = null!, _redoBtn = null!;

    public static readonly (string Id, string Glyph)[] Sections =
    [
        ("appearance", Glyphs.Palette), ("spaces", Glyphs.Space), ("dock", Glyphs.Window), ("layout", Glyphs.Grid),
        ("widgets", Glyphs.Widgets), ("sound", Glyphs.Volume), ("performance", Glyphs.Speed), ("silence", Glyphs.Music),
        ("hotkeys", Glyphs.Keyboard), ("launch", Glyphs.Rocket), ("organize", Glyphs.Organize), ("capsule", Glyphs.History),
        ("privacy", Glyphs.Shield), ("accessibility", ""), ("general", Glyphs.Settings), ("about", Glyphs.Info),
    ];

    public StudioWindow(OrbitHost host, string? section = null)
    {
        _host = host;
        _baseline = ConfigCloner.Clone(host.Config);
        Style = UiFactory.S("Orbit.Window");
        Title = "ORBIT Studio";
        Width = 1120;
        Height = 760;
        MinWidth = 900;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-256.png"));

        var root = new DockPanel();
        // Sidebar
        var side = new DockPanel { Width = 236, Margin = new Thickness(16, 18, 8, 16) };
        DockPanel.SetDock(side, Dock.Left);
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 18) };
        brand.Children.Add(UiFactory.Logo(30));
        var bt = new StackPanel { Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        bt.Children.Add(UiFactory.Text("ORBIT Studio", "Orbit.Text.Subtitle"));
        bt.Children.Add(UiFactory.Text("KB - ORBIT · Castro Labs", "Orbit.Text.Caption"));
        brand.Children.Add(bt);
        brand.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        DockPanel.SetDock(brand, Dock.Top);
        side.Children.Add(brand);
        foreach (var (id, glyph) in Sections)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(UiFactory.Glyph(glyph, 14));
            sp.Children.Add(new TextBlock { Text = Loc.T("studio.nav." + id), Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            var rb = new RadioButton { Content = sp, GroupName = "studioNav", Tag = id, Style = UiFactory.S("Orbit.NavItem") };
            System.Windows.Automation.AutomationProperties.SetName(rb, Loc.T("studio.nav." + id));
            rb.Checked += (_, _) => Show(id);
            _nav.Children.Add(rb);
        }
        side.Children.Add(new ScrollViewer { Content = _nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false });
        root.Children.Add(side);

        // Footer
        var footer = new DockPanel { Margin = new Thickness(24, 10, 24, 18) };
        DockPanel.SetDock(footer, Dock.Bottom);
        _undoBtn = UiFactory.IconButton(Glyphs.Undo, Loc.T("studio.undo") + " (Ctrl+Z)", Undo);
        _redoBtn = UiFactory.IconButton(Glyphs.Redo, Loc.T("studio.redo") + " (Ctrl+Y)", Redo);
        var left = new StackPanel { Orientation = Orientation.Horizontal };
        left.Children.Add(_undoBtn);
        left.Children.Add(_redoBtn);
        var reset = UiFactory.Button(Loc.T("studio.resetSection"), ResetSection, "Orbit.Button.Ghost", Glyphs.History);
        reset.Margin = new Thickness(8, 0, 0, 0);
        left.Children.Add(reset);
        DockPanel.SetDock(left, Dock.Left);
        footer.Children.Add(left);
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = UiFactory.Button(Loc.T("studio.cancel"), CancelChanges, "Orbit.Button.Ghost");
        cancel.Margin = new Thickness(0, 0, 8, 0);
        right.Children.Add(cancel);
        var apply = UiFactory.Button(Loc.T("studio.apply"), ApplyChanges, "Orbit.Button.Accent", Glyphs.Check);
        apply.MinWidth = 120;
        right.Children.Add(apply);
        footer.Children.Add(right);
        root.Children.Add(footer);

        // Header + content
        var header = new DockPanel { Margin = new Thickness(24, 18, 14, 0), Background = Brushes.Transparent };
        DockPanel.SetDock(header, Dock.Top);
        var close = UiFactory.IconButton(Glyphs.Close, Loc.T("common.close"), Close);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var min = UiFactory.IconButton(Glyphs.Minimize, Loc.T("common.minimize"), () => WindowState = WindowState.Minimized);
        DockPanel.SetDock(min, Dock.Right);
        header.Children.Add(min);
        header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        header.Children.Add(new Border());
        root.Children.Add(header);
        _scroll = new ScrollViewer { Content = _content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(24, 0, 28, 0), Focusable = false };
        root.Children.Add(_scroll);

        Content = new ContentControl { Style = UiFactory.S("Orbit.WindowFrame"), Content = root };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z) { Undo(); e.Handled = true; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y) { Redo(); e.Handled = true; }
            if (e.Key == Key.Escape) { Close(); e.Handled = true; }
        };
        Loaded += (_, _) => Motion.Settle((FrameworkElement)Content, 0.97, 220);
        Select(section ?? "appearance");
    }

    public void Select(string section)
    {
        foreach (RadioButton rb in _nav.Children)
        {
            if ((string)rb.Tag == section) { rb.IsChecked = true; return; }
        }
        Show(section);
    }

    private void Show(string id)
    {
        _section = id;
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 24), MaxWidth = 760, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(Hero(id));
        switch (id)
        {
            case "appearance": BuildAppearance(panel); break;
            case "spaces": BuildSpaces(panel); break;
            case "dock": BuildDock(panel); break;
            case "layout": BuildLayout(panel); break;
            case "widgets": BuildWidgets(panel); break;
            case "sound": BuildSound(panel); break;
            case "performance": BuildPerformance(panel); break;
            case "silence": BuildSilence(panel); break;
            case "hotkeys": BuildHotkeys(panel); break;
            case "launch": BuildLaunch(panel); break;
            case "organize": BuildOrganize(panel); break;
            case "capsule": BuildCapsules(panel); break;
            case "privacy": BuildPrivacy(panel); break;
            case "accessibility": BuildAccessibility(panel); break;
            case "general": BuildGeneral(panel); break;
            case "about": BuildAbout(panel); break;
        }
        _content.Content = panel;
        _scroll.ScrollToTop();
        Motion.SlideIn(panel, 0, 8, 200);
        UpdateUndoButtons();
    }

    /// <summary>Coloured section banner: theme gradient (mirrored on alternate sections), a lit glyph and a watermark.</summary>
    private static FrameworkElement Hero(string id)
    {
        var index = Array.FindIndex(Sections, x => x.Id == id);
        var glyph = index >= 0 ? Sections[index].Glyph : Glyphs.Settings;
        var g = new Grid { Margin = new Thickness(0, 0, 0, 22), MinHeight = 118, ClipToBounds = true };
        var bg = new Border();
        bg.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.HeroGradient");
        bg.SetResourceReference(Border.CornerRadiusProperty, "Orbit.Radius.Large");
        if (index % 2 == 1) { bg.RenderTransformOrigin = new Point(0.5, 0.5); bg.RenderTransform = new ScaleTransform(-1, 1); }
        g.Children.Add(bg);
        var watermark = UiFactory.Glyph(glyph, 150, "Orbit.Brush.Accent2");
        watermark.Opacity = 0.13;
        watermark.HorizontalAlignment = HorizontalAlignment.Right;
        watermark.VerticalAlignment = VerticalAlignment.Center;
        watermark.Margin = new Thickness(0, -20, -18, -40);
        g.Children.Add(watermark);
        var rim = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
        rim.SetResourceReference(Border.BorderBrushProperty, "Orbit.Brush.NeonRim");
        rim.SetResourceReference(Border.CornerRadiusProperty, "Orbit.Radius.Large");
        g.Children.Add(rim);

        var row = new DockPanel { Margin = new Thickness(24, 20, 24, 20) };
        var badge = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center };
        badge.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.NeonGradient");
        badge.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        badge.Child = UiFactory.Glyph(glyph, 26, "Orbit.Brush.AccentText");
        DockPanel.SetDock(badge, Dock.Left);
        row.Children.Add(badge);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(UiFactory.Text(Loc.T("studio.nav." + id), "Orbit.Text.Display"));
        var sub = UiFactory.Text(Loc.T("studio.desc." + id), "Orbit.Text.Secondary");
        sub.Margin = new Thickness(0, 4, 0, 0);
        sub.TextWrapping = TextWrapping.Wrap;
        text.Children.Add(sub);
        row.Children.Add(text);
        g.Children.Add(row);
        Motion.Settle(badge, 0.6, 360);
        return g;
    }

    // ================================================================== change tracking

    /// <summary>Records an undo point (coalescing rapid slider drags) and applies a change live.</summary>
    private void Change(Action mutate, bool appearance = true, bool sound = false, bool dock = false, bool spaces = false)
    {
        if ((DateTime.UtcNow - _lastPush).TotalMilliseconds > 450)
        {
            _undo.Push(_host.Config);
        }
        _lastPush = DateTime.UtcNow;
        mutate();
        if (appearance) _host.ApplyAppearance();
        if (sound) _host.ApplySound();
        if (dock) _host.NotifyDockChanged();
        if (spaces) _host.NotifySpacesChanged();
        _host.MarkDirty();
        UpdateUndoButtons();
    }

    private void UpdateUndoButtons()
    {
        _undoBtn.IsEnabled = _undo.CanUndo;
        _redoBtn.IsEnabled = _undo.CanRedo;
    }

    private void Undo()
    {
        if (!_undo.CanUndo) return;
        _host.ReplaceConfig(_undo.Undo(_host.Config));
        Show(_section);
    }

    private void Redo()
    {
        if (!_undo.CanRedo) return;
        _host.ReplaceConfig(_undo.Redo(_host.Config));
        Show(_section);
    }

    private void CancelChanges()
    {
        _host.ReplaceConfig(ConfigCloner.Clone(_baseline));
        _undo.Clear();
        _host.ShowToast(Loc.T("studio.cancelled"));
        Close();
    }

    /// <summary>For snapshot rendering: shows a section and detaches the visual root.</summary>
    public FrameworkElement DetachRoot(string section)
    {
        Select(section);
        var c = (FrameworkElement)Content;
        Content = null;
        return c;
    }

    private void ResetBaseline()
    {
        _baseline = ConfigCloner.Clone(_host.Config);
        _undo.Clear();
        UpdateUndoButtons();
    }

    private void ApplyChanges()
    {
        _host.SaveNow();
        _baseline = ConfigCloner.Clone(_host.Config);
        _undo.Clear();
        _host.Sound.Play(SoundEvents.Save);
        _host.ShowToast(Loc.T("studio.applied"));
        UpdateUndoButtons();
    }

    private void ResetSection()
    {
        if (!OrbitDialog.Confirm(Loc.T("studio.resetSection"), Loc.T("studio.resetSectionBody", Loc.T("studio.nav." + _section)))) return;
        var d = new DefaultConfigFactory(_host.Config.Language).CreateDefault();
        Change(() =>
        {
            var c = _host.Config;
            switch (_section)
            {
                case "appearance": case "accessibility": c.Appearance = d.Appearance; break;
                case "dock": var items = c.Dock.Items; c.Dock = d.Dock; c.Dock.Items = items; break;
                case "layout": c.Layout = d.Layout; break;
                case "widgets": var notes = c.Widgets.Notes; var ev = c.Widgets.Events; c.Widgets = d.Widgets; c.Widgets.Notes = notes; c.Widgets.Events = ev; break;
                case "sound": c.Sound = d.Sound; break;
                case "performance": c.Performance = d.Performance; break;
                case "silence": c.StudioSilence = d.StudioSilence; break;
                case "hotkeys": c.Hotkeys = d.Hotkeys; break;
                case "privacy": c.Privacy = d.Privacy; break;
            }
        }, appearance: true, sound: true, dock: true);
        App.Instance.ReapplyServices();
        Show(_section);
    }

    // ================================================================== builders

    private static TextBlock Heading(string text)
    {
        var t = UiFactory.Text(text, "Orbit.Text.Overline");
        t.Margin = new Thickness(0, 22, 0, 10);
        return t;
    }

    private static FrameworkElement Row(string label, UIElement control, string? description = null)
    {
        var grid = new Grid { Margin = new Thickness(0, 6, 0, 6) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 24, 0) };
        left.Children.Add(UiFactory.Text(label));
        if (description is not null)
        {
            var d = UiFactory.Text(description, "Orbit.Text.Caption");
            d.Margin = new Thickness(0, 2, 0, 0);
            left.Children.Add(d);
        }
        grid.Children.Add(left);
        Grid.SetColumn((UIElement)control, 1);
        if (control is FrameworkElement fe && fe.HorizontalAlignment == HorizontalAlignment.Stretch && control is not Slider and not TextBox and not ComboBox)
        {
            fe.HorizontalAlignment = HorizontalAlignment.Left;
        }
        grid.Children.Add(control);
        return grid;
    }

    private FrameworkElement SliderRow(string label, double min, double max, double value, Action<double> set, Func<double, string> format, string? description = null, double step = 0.01)
    {
        var host = new DockPanel();
        var valueText = new TextBlock { Width = 56, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Style = UiFactory.S("Orbit.Text.Secondary"), Text = format(value) };
        DockPanel.SetDock(valueText, Dock.Right);
        host.Children.Add(valueText);
        var s = new Slider { Minimum = min, Maximum = max, Value = value, SmallChange = step, LargeChange = (max - min) / 10, Margin = new Thickness(0, 0, 8, 0) };
        System.Windows.Automation.AutomationProperties.SetName(s, label);
        s.ValueChanged += (_, e) =>
        {
            valueText.Text = format(e.NewValue);
            set(e.NewValue);
        };
        host.Children.Add(s);
        var row = Row(label, host, description);
        host.HorizontalAlignment = HorizontalAlignment.Stretch;
        return row;
    }

    private static CheckBox Toggle(string label, bool value, Action<bool> set)
    {
        var c = new CheckBox { Content = label, IsChecked = value };
        c.Checked += (_, _) => set(true);
        c.Unchecked += (_, _) => set(false);
        return c;
    }

    private static string Pct(double v) => $"{v * 100:0} %";

    private static Border Banner(string text, string brush, string glyph)
    {
        var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 6, 0, 6), BorderThickness = new Thickness(1) };
        b.SetResourceReference(Border.BorderBrushProperty, brush);
        b.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Hover");
        var sp = new DockPanel();
        var g = UiFactory.Glyph(glyph, 14, brush);
        g.Margin = new Thickness(0, 0, 10, 0);
        g.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(g, Dock.Left);
        sp.Children.Add(g);
        sp.Children.Add(UiFactory.Text(text));
        b.Child = sp;
        return b;
    }
}
