using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Services;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>
/// First-run wizard: language, look, performance, sound, layout and an optional (reference-only)
/// desktop import. Every step can be skipped; skipping keeps safe defaults.
/// </summary>
public sealed class WelcomeWindow : Window
{
    private readonly OrbitHost _host;
    private readonly ContentControl _page = new();
    private readonly StackPanel _dots = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private Button _next = null!, _back = null!;
    private int _step;
    private bool _importDesktop;
    private const int Steps = 6;

    public WelcomeWindow(OrbitHost host)
    {
        _host = host;
        Style = UiFactory.S("Orbit.Window");
        Title = "KB - ORBIT";
        Width = 940;
        Height = 640;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-256.png"));
        Content = BuildFrame();
        Render();
    }

    /// <summary>Builds a detached copy of a given step for snapshot rendering.</summary>
    public FrameworkElement DetachRoot(int step)
    {
        _step = step;
        Render();
        var root = (FrameworkElement)Content;
        Content = null;
        return root;
    }

    private FrameworkElement BuildFrame()
    {
        var frame = new ContentControl { Style = UiFactory.S("Orbit.WindowFrame") };
        var dock = new DockPanel();
        var footer = new DockPanel { Margin = new Thickness(36, 0, 36, 26) };
        _next = UiFactory.Button(Loc.T("welcome.next"), Next, "Orbit.Button.Accent");
        _next.MinWidth = 120;
        DockPanel.SetDock(_next, Dock.Right);
        footer.Children.Add(_next);
        _back = UiFactory.Button(Loc.T("welcome.back"), () => { if (_step > 0) { _step--; Render(); } }, "Orbit.Button.Ghost");
        _back.Margin = new Thickness(0, 0, 8, 0);
        DockPanel.SetDock(_back, Dock.Right);
        footer.Children.Add(_back);
        var skip = UiFactory.Button(Loc.T("welcome.skip"), Finish, "Orbit.Button.Ghost");
        DockPanel.SetDock(skip, Dock.Left);
        footer.Children.Add(skip);
        _dots.HorizontalAlignment = HorizontalAlignment.Center;
        footer.Children.Add(_dots);
        DockPanel.SetDock(footer, Dock.Bottom);
        dock.Children.Add(footer);
        _page.Margin = new Thickness(44, 36, 44, 16);
        dock.Children.Add(_page);
        frame.Content = dock;
        frame.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed && e.OriginalSource is Border or Grid or StackPanel or DockPanel) DragMove(); };
        return frame;
    }

    private void Render()
    {
        _page.Content = _step switch
        {
            0 => Intro(),
            1 => LanguagePage(),
            2 => Look(),
            3 => Performance(),
            4 => LayoutStep(),
            _ => Import(),
        };
        _back.Visibility = _step == 0 ? Visibility.Hidden : Visibility.Visible;
        _next.Content = _step == Steps - 1 ? Loc.T("welcome.finish") : Loc.T("welcome.next");
        _dots.Children.Clear();
        for (var i = 0; i < Steps; i++)
        {
            var d = new Border { Width = i == _step ? 22 : 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(3, 0, 3, 0) };
            d.SetResourceReference(Border.BackgroundProperty, i == _step ? "Orbit.Brush.Accent" : "Orbit.Brush.Border");
            _dots.Children.Add(d);
        }
        if (_page.Content is UIElement el) Motion.FadeIn(el);
    }

    private void Next()
    {
        _host.Sound.Play(SoundEvents.Confirm);
        if (_step < Steps - 1) { _step++; Render(); }
        else Finish();
    }

    private void Finish()
    {
        if (_importDesktop)
        {
            try
            {
                var items = ShortcutScanner.ScanDesktop();
                if (items.Count > 0)
                {
                    var panels = SmartOrganize.BuildPanels(SmartOrganize.Suggest(items), c => Loc.T("organize.cat." + c));
                    var home = _host.Config.Spaces.FirstOrDefault() ?? _host.ActiveSpace;
                    // Imported panels go to the right of the default ones to avoid overlapping them.
                    foreach (var p in panels) p.X += 420;
                    home.Panels.AddRange(panels);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn("desktop import skipped: " + ex.Message);
            }
        }
        _host.Config.FirstRunCompleted = true;
        _host.SaveNow();
        _host.NotifySpacesChanged();
        _host.Sound.Play(SoundEvents.Startup);
        DialogResult = true;
    }

    // ---------------------------------------------------------------- pages

    private static StackPanel Page(string title, string body)
    {
        var sp = new StackPanel();
        sp.Children.Add(UiFactory.Text(title, "Orbit.Text.Display"));
        var b = UiFactory.Text(body, "Orbit.Text.Secondary", 15);
        b.Margin = new Thickness(0, 8, 0, 24);
        b.MaxWidth = 720;
        b.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(b);
        return sp;
    }

    private FrameworkElement Intro()
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(300) });
        g.ColumnDefinitions.Add(new ColumnDefinition());
        var logo = new Image { Source = new BitmapImage(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-noplate-512.png")), Width = 240, Height = 240, VerticalAlignment = VerticalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        g.Children.Add(logo);
        var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(sp, 1);
        sp.Children.Add(UiFactory.Text("CASTRO LABS", "Orbit.Text.Overline"));
        sp.Children.Add(UiFactory.Text("KB - ORBIT", "Orbit.Text.Display", 44));
        sp.Children.Add(UiFactory.Text(Loc.T("brand.slogan"), "Orbit.Text.Title"));
        var b = UiFactory.Text(Loc.T("welcome.introBody"), "Orbit.Text.Secondary", 15);
        b.Margin = new Thickness(0, 18, 0, 0);
        sp.Children.Add(b);
        var safe = UiFactory.Text(Loc.T("welcome.safety", _host.Config.Hotkeys.EmergencyExit), "Orbit.Text.Caption");
        safe.Margin = new Thickness(0, 16, 0, 0);
        sp.Children.Add(safe);
        g.Children.Add(sp);
        return g;
    }

    private FrameworkElement LanguagePage()
    {
        var sp = Page(Loc.T("welcome.langTitle"), Loc.T("welcome.langBody"));
        var wrap = new WrapPanel();
        foreach (var (code, name) in Loc.Available)
        {
            var c = code;
            var b = new Button { Content = name, Width = 200, Height = 64, FontSize = 17, Margin = new Thickness(0, 0, 12, 12), Style = UiFactory.S(_host.Config.Language == code ? "Orbit.Button.Accent" : "Orbit.ButtonBase") };
            b.Click += (_, _) =>
            {
                _host.Config.Language = c;
                Loc.SetLanguage(c);
                var keep = _step;
                Content = BuildFrame();
                _step = keep;
                Render();
            };
            wrap.Children.Add(b);
        }
        sp.Children.Add(wrap);
        return sp;
    }

    private FrameworkElement Look()
    {
        var sp = Page(Loc.T("welcome.lookTitle"), Loc.T("welcome.lookBody"));
        var wrap = new WrapPanel();
        foreach (var t in _host.Themes.Ordered())
        {
            var id = t.Id;
            var selected = _host.Config.Appearance.ThemeId == id;
            var b = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), Padding = new Thickness(4), Margin = new Thickness(0, 0, 10, 10), Width = 190, HorizontalContentAlignment = HorizontalAlignment.Stretch };
            var inner = new StackPanel();
            var img = new Border { Height = 96, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(selected ? 2 : 1) };
            img.SetResourceReference(Border.BorderBrushProperty, selected ? "Orbit.Brush.Accent" : "Orbit.Brush.Border");
            var thumb = Path.Combine(AppContext.BaseDirectory, "Wallpapers", "thumb-" + Path.GetFileNameWithoutExtension(t.Wallpaper) + ".jpg");
            if (File.Exists(thumb))
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 380;
                bmp.UriSource = new Uri(thumb);
                bmp.EndInit();
                bmp.Freeze();
                img.Background = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill };
            }
            else
            {
                img.Background = new SolidColorBrush(ThemeManager.ToColor(t.Colors["Background"]));
            }
            inner.Children.Add(img);
            var name = UiFactory.Text(t.Name, "Orbit.Text.Subtitle", 13);
            name.Margin = new Thickness(2, 6, 0, 2);
            inner.Children.Add(name);
            b.Content = inner;
            b.Click += (_, _) =>
            {
                App.Instance.SetTheme(id);
                _host.Config.Appearance.Depth = t.DefaultDepth;
                Render();
            };
            wrap.Children.Add(b);
        }
        sp.Children.Add(wrap);
        return sp;
    }

    private FrameworkElement Performance()
    {
        var sp = Page(Loc.T("welcome.perfTitle"), Loc.T("welcome.perfBody"));
        foreach (var m in Enum.GetValues<PerformanceMode>())
        {
            var mode = m;
            var b = new Button { Style = UiFactory.S(_host.Config.Performance.Mode == m ? "Orbit.Button.Accent" : "Orbit.ButtonBase"), HorizontalContentAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 10, 16, 10), MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Left };
            var inner = new StackPanel();
            inner.Children.Add(new TextBlock { Text = m.ToString().ToUpperInvariant(), FontWeight = FontWeights.SemiBold, FontSize = 15 });
            inner.Children.Add(new TextBlock { Text = Loc.T("perf.desc." + m), TextWrapping = TextWrapping.Wrap, Opacity = 0.85 });
            b.Content = inner;
            b.Click += (_, _) =>
            {
                _host.Config.Performance.Mode = mode;
                _host.ApplyAppearance();
                Render();
            };
            sp.Children.Add(b);
        }
        var sound = new CheckBox { Content = Loc.T("welcome.sounds"), IsChecked = _host.Config.Sound.Enabled, Margin = new Thickness(0, 14, 0, 0) };
        sound.Checked += (_, _) => { _host.Config.Sound.Enabled = true; _host.ApplySound(); _host.Sound.Play(SoundEvents.Confirm); };
        sound.Unchecked += (_, _) => { _host.Config.Sound.Enabled = false; _host.ApplySound(); };
        sp.Children.Add(sound);
        return sp;
    }

    private FrameworkElement LayoutStep()
    {
        var sp = Page(Loc.T("welcome.layoutTitle"), Loc.T("welcome.layoutBody"));
        var a = _host.Config.Appearance;
        sp.Children.Add(UiFactory.Text(Loc.T("studio.tabPlacement"), "Orbit.Text.Subtitle"));
        var tabs = UiFactory.Segment([(TabPlacement.Top, Loc.T("placement.Top")), (TabPlacement.Left, Loc.T("placement.Left")), (TabPlacement.Right, Loc.T("placement.Right"))], a.TabPlacement, v => { a.TabPlacement = v; _host.ApplyAppearance(); });
        tabs.Margin = new Thickness(0, 8, 0, 18);
        tabs.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(tabs);
        var d = _host.Config.Dock;
        sp.Children.Add(UiFactory.Text(Loc.T("dock.position"), "Orbit.Text.Subtitle"));
        var dock = UiFactory.Segment([(Edge.Bottom, Loc.T("edge.Bottom")), (Edge.Top, Loc.T("edge.Top")), (Edge.Left, Loc.T("edge.Left")), (Edge.Right, Loc.T("edge.Right"))], d.Position, v => { d.Position = v; _host.NotifyDockChanged(); });
        dock.Margin = new Thickness(0, 8, 0, 18);
        dock.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(dock);
        var enabled = new CheckBox { Content = Loc.T("dock.enabled"), IsChecked = d.Enabled };
        enabled.Checked += (_, _) => { d.Enabled = true; _host.NotifyDockChanged(); };
        enabled.Unchecked += (_, _) => { d.Enabled = false; _host.NotifyDockChanged(); };
        sp.Children.Add(enabled);
        var auto = new CheckBox { Content = Loc.T("general.autostart"), IsChecked = StartupRegistration.IsEnabled(), Margin = new Thickness(0, 10, 0, 0) };
        auto.Checked += (_, _) => { StartupRegistration.Set(true, Environment.ProcessPath ?? ""); _host.Config.StartWithWindows = true; };
        auto.Unchecked += (_, _) => { StartupRegistration.Set(false, Environment.ProcessPath ?? ""); _host.Config.StartWithWindows = false; };
        sp.Children.Add(auto);
        return sp;
    }

    private FrameworkElement Import()
    {
        var sp = Page(Loc.T("welcome.importTitle"), Loc.T("welcome.importBody"));
        var cb = new CheckBox { Content = Loc.T("welcome.importOption"), IsChecked = _importDesktop };
        cb.Checked += (_, _) => _importDesktop = true;
        cb.Unchecked += (_, _) => _importDesktop = false;
        sp.Children.Add(cb);
        var note = UiFactory.Text(Loc.T("welcome.importNote"), "Orbit.Text.Caption");
        note.Margin = new Thickness(0, 12, 0, 0);
        sp.Children.Add(note);
        var keys = new StackPanel { Margin = new Thickness(0, 28, 0, 0) };
        keys.Children.Add(UiFactory.Text(Loc.T("welcome.keysTitle"), "Orbit.Text.Subtitle"));
        var h = _host.Config.Hotkeys;
        foreach (var (k, v) in new[] { ("hotkeys.command", h.Command), ("hotkeys.ghost", h.Ghost), ("hotkeys.studio", h.Studio), ("hotkeys.emergency", h.EmergencyExit) })
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0), MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Left };
            var chip = new Border { Style = UiFactory.S("Orbit.Chip"), Child = new TextBlock { Text = v } };
            DockPanel.SetDock(chip, Dock.Right);
            row.Children.Add(chip);
            row.Children.Add(UiFactory.Text(Loc.T(k), "Orbit.Text"));
            keys.Children.Add(row);
        }
        sp.Children.Add(keys);
        return sp;
    }
}
