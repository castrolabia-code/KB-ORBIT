using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orbit.App.Services;
using Orbit.App.ViewModels;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.UI;

namespace Orbit.App.Views;

/// <summary>
/// Executable component gallery: every control of the design system rendered with the live theme,
/// in all its states. It is the visual QA reference and is rendered to PNG by the CI snapshot mode.
/// </summary>
public sealed class GalleryWindow : Window
{
    private readonly OrbitHost _host;
    private readonly Grid _root = new();

    public GalleryWindow(OrbitHost host)
    {
        _host = host;
        Style = UiFactory.S("Orbit.Window");
        Title = "KB - ORBIT · Component Gallery";
        Width = 1240;
        Height = 860;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-256.png"));
        var frame = new ContentControl { Style = UiFactory.S("Orbit.WindowFrame") };
        var dock = new DockPanel();
        var header = new DockPanel { Margin = new Thickness(24, 16, 16, 8), Background = Brushes.Transparent };
        header.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove(); };
        var close = UiFactory.IconButton(Glyphs.Close, Loc.T("common.close"), Close);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        var themes = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 12, 0) };
        foreach (var t in host.Themes.Ordered())
        {
            var id = t.Id;
            var b = new Button { Content = t.Name, Style = UiFactory.S(host.Config.Appearance.ThemeId == id ? "Orbit.Button.Accent" : "Orbit.Button.Ghost"), Margin = new Thickness(0, 0, 4, 0), Padding = new Thickness(10, 4, 10, 4) };
            b.Click += (_, _) => { App.Instance.SetTheme(id); Rebuild(); };
            themes.Children.Add(b);
        }
        DockPanel.SetDock(themes, Dock.Right);
        header.Children.Add(themes);
        var logo = UiFactory.Logo(28);
        logo.Margin = new Thickness(0, 0, 12, 0);
        header.Children.Add(logo);
        header.Children.Add(UiFactory.Text("Component Gallery", "Orbit.Text.Title"));
        DockPanel.SetDock(header, Dock.Top);
        dock.Children.Add(header);
        dock.Children.Add(new ScrollViewer { Content = _root, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(24, 8, 24, 24) });
        frame.Content = dock;
        Content = frame;
        Rebuild();
    }

    private void Rebuild()
    {
        _root.Children.Clear();
        _root.Children.Add(BuildContent(_host));
    }

    /// <summary>The gallery body, also used standalone by the snapshot renderer.</summary>
    public static FrameworkElement BuildContent(OrbitHost host)
    {
        var cols = new Grid();
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        cols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        cols.ColumnDefinitions.Add(new ColumnDefinition());
        var left = new StackPanel();
        var right = new StackPanel();
        Grid.SetColumn(right, 2);
        cols.Children.Add(left);
        cols.Children.Add(right);

        // Typography
        var type = new StackPanel();
        type.Children.Add(UiFactory.Text("DISPLAY · ORBIT", "Orbit.Text.Overline"));
        type.Children.Add(UiFactory.Text("Your universe.", "Orbit.Text.Display"));
        type.Children.Add(UiFactory.Text("Title — Espacios de trabajo", "Orbit.Text.Title"));
        type.Children.Add(UiFactory.Text("Subtitle — Paneles y accesos", "Orbit.Text.Subtitle"));
        type.Children.Add(UiFactory.Text("Body — Organiza tu escritorio sin tocar tus archivos.", "Orbit.Text"));
        type.Children.Add(UiFactory.Text("Secondary — Texto de apoyo con contraste AA.", "Orbit.Text.Secondary"));
        type.Children.Add(UiFactory.Text("Caption — 12:45 · 3 elementos", "Orbit.Text.Caption"));
        left.Children.Add(Section("Typography", type));

        // Colour tokens
        var sw = new WrapPanel();
        foreach (var token in new[] { "Background", "Surface", "SurfaceRaised", "SurfaceSunken", "Border", "Accent", "AccentStrong", "TextPrimary", "TextSecondary", "Success", "Warning", "Error" })
        {
            var sp = new StackPanel { Width = 92, Margin = new Thickness(0, 0, 8, 10) };
            var b = new Border { Height = 40, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) };
            b.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush." + token);
            b.SetResourceReference(Border.BorderBrushProperty, "Orbit.Brush.Border");
            sp.Children.Add(b);
            sp.Children.Add(UiFactory.Text(token, "Orbit.Text.Caption"));
            sw.Children.Add(sp);
        }
        left.Children.Add(Section("Color tokens", sw));

        // Buttons
        var btns = new WrapPanel();
        void Add(UIElement e) { if (e is FrameworkElement f) f.Margin = new Thickness(0, 0, 8, 8); btns.Children.Add(e); }
        Add(UiFactory.Button("Primary", () => { }, "Orbit.Button.Accent", Glyphs.Check));
        Add(UiFactory.Button("Default", () => { }));
        Add(UiFactory.Button("Ghost", () => { }, "Orbit.Button.Ghost"));
        Add(UiFactory.Button("Danger", () => { }, "Orbit.Button.Danger", Glyphs.Delete));
        var dis = UiFactory.Button("Disabled", () => { });
        dis.IsEnabled = false;
        Add(dis);
        Add(UiFactory.IconButton(Glyphs.Settings, "Icon", () => { }));
        Add(UiFactory.IconButton(Glyphs.Search, "Icon", () => { }));
        left.Children.Add(Section("Buttons", btns));

        // Inputs
        var inputs = new StackPanel();
        inputs.Children.Add(new TextBox { Text = "Buscar en ORBIT…", Margin = new Thickness(0, 0, 0, 10) });
        var combo = new ComboBox { Margin = new Thickness(0, 0, 0, 10) };
        combo.Items.Add(new ComboBoxItem { Content = "Orbital Titanium", IsSelected = true });
        combo.Items.Add(new ComboBoxItem { Content = "Arctic" });
        inputs.Children.Add(combo);
        inputs.Children.Add(new Slider { Minimum = 0, Maximum = 1, Value = 0.62, Margin = new Thickness(0, 0, 0, 10) });
        inputs.Children.Add(new CheckBox { Content = "Switch on", IsChecked = true, Margin = new Thickness(0, 0, 0, 6) });
        inputs.Children.Add(new CheckBox { Content = "Switch off", IsChecked = false, Margin = new Thickness(0, 0, 0, 6) });
        inputs.Children.Add(new CheckBox { Content = "Disabled", IsChecked = true, IsEnabled = false, Margin = new Thickness(0, 0, 0, 10) });
        inputs.Children.Add(UiFactory.Segment([(PerformanceMode.Eco, "ECO"), (PerformanceMode.Balanced, "BALANCED"), (PerformanceMode.Premium, "PREMIUM")], PerformanceMode.Balanced, _ => { }));
        left.Children.Add(Section("Inputs", inputs));

        // Tabs
        var tabs = new StackPanel { Orientation = Orientation.Horizontal };
        var i = 0;
        foreach (var s in host.Config.Spaces.Take(5))
        {
            var rb = new RadioButton { Style = UiFactory.S("Orbit.Tab"), GroupName = "gallery-tabs", IsChecked = i++ == 0 };
            var c = new StackPanel { Orientation = Orientation.Horizontal };
            var g = UiFactory.Glyph(s.Glyph, 14);
            g.Margin = new Thickness(0, 0, 8, 0);
            c.Children.Add(g);
            c.Children.Add(new TextBlock { Text = s.Name, VerticalAlignment = VerticalAlignment.Center });
            rb.Content = c;
            tabs.Children.Add(rb);
        }
        var tabHost = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(4) };
        tabHost.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.TabStrip");
        tabHost.Child = tabs;
        right.Children.Add(Section("Spaces tabs", tabHost));

        // Panel sample with real tiles
        var tiles = new WrapPanel();
        var sample = host.Config.Spaces.SelectMany(s => s.Panels).SelectMany(p => p.Items).Take(6).ToList();
        foreach (var it in sample)
        {
            tiles.Children.Add(new ItemTile(new ItemViewModel(it, true), host, "gallery", false, host.Config.Appearance.IconSize));
        }
        var panelCard = new StackPanel();
        var ph = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var pg = UiFactory.Glyph(Glyphs.Folder, 14, "Orbit.Brush.Accent");
        pg.Margin = new Thickness(0, 0, 10, 0);
        ph.Children.Add(pg);
        ph.Children.Add(UiFactory.Text(Loc.T("gallery.panel"), "Orbit.Text.Subtitle"));
        panelCard.Children.Add(ph);
        panelCard.Children.Add(tiles);
        right.Children.Add(Section("Panel", UiFactory.Card(panelCard)));

        // Chips, banners, list
        var misc = new StackPanel();
        var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        foreach (var c in new[] { "Apps", "Carpetas", "Studio Silence", "PREMIUM" })
        {
            var chip = new Border { Style = UiFactory.S("Orbit.Chip"), Margin = new Thickness(0, 0, 6, 6), Child = new TextBlock { Text = c } };
            chips.Children.Add(chip);
        }
        misc.Children.Add(chips);
        var list = new ListBox { Height = 156 };
        foreach (var n in new[] { "Documentos", "Descargas", "Configuración", "Administrador de tareas" }) list.Items.Add(n);
        list.SelectedIndex = 1;
        misc.Children.Add(list);
        var inset = new Border { Style = UiFactory.S("Orbit.Inset"), Margin = new Thickness(0, 10, 0, 0), Child = UiFactory.Text("Inset surface · " + Loc.T("gallery.inset"), "Orbit.Text.Secondary") };
        misc.Children.Add(inset);
        right.Children.Add(Section("Lists & chips", misc));

        // Elevation
        var elev = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var key in new[] { "Orbit.Effect.ShadowSoft", "Orbit.Effect.Shadow", "Orbit.Effect.AccentGlow" })
        {
            var b = new Border { Width = 120, Height = 70, Margin = new Thickness(0, 0, 18, 10), CornerRadius = new CornerRadius(12) };
            b.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.SurfaceRaised");
            b.SetResourceReference(EffectProperty, key);
            b.Child = new TextBlock { Text = key.Replace("Orbit.Effect.", ""), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Style = UiFactory.S("Orbit.Text.Caption") };
            elev.Children.Add(b);
        }
        right.Children.Add(Section("Elevation", elev));
        return cols;
    }

    private static FrameworkElement Section(string title, UIElement content)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 18) };
        var t = UiFactory.Text(title.ToUpperInvariant(), "Orbit.Text.Overline");
        t.Margin = new Thickness(0, 0, 0, 10);
        sp.Children.Add(t);
        sp.Children.Add(content);
        return sp;
    }
}
