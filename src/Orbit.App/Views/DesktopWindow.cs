using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Layout;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Services;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>
/// The ORBIT desktop layer for one monitor: wallpaper, spaces bar, panels, widgets and toasts.
/// It is a normal window kept at the bottom of the Z-order and hidden from Alt+Tab; Explorer's
/// own desktop stays intact underneath, so closing ORBIT always restores the original experience.
/// </summary>
// Owned disposables are released in OnExit/OnClosed, the WPF lifecycle hooks for this type.
#pragma warning disable CA1001
public sealed class DesktopWindow : Window, IDesktopSurface
#pragma warning restore CA1001
{
    private readonly OrbitHost _host;
    private MonitorInfo _monitor;
    private readonly Grid _root = new();
    private readonly Image _wallpaper = new() { Stretch = Stretch.Fill };
    private readonly Canvas _canvas = new() { ClipToBounds = true };
    private readonly Canvas _guides = new() { IsHitTestVisible = false };
    private readonly Border _barHost = new();
    private readonly StackPanel _empty = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly StackPanel _toastHost = new() { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 110) };
    private readonly Button _ghostPill;
    private WidgetSidebar? _widgets;
    private string? _wallpaperPath;
    private ImageSource? _backdrop;
    private readonly List<PanelView> _panelViews = [];

    public bool IsPrimary { get; private set; }

    public DesktopWindow(OrbitHost host, MonitorInfo monitor)
    {
        _host = host;
        _monitor = monitor;
        IsPrimary = monitor.IsPrimary;
        Title = "KB - ORBIT Desktop";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        UseLayoutRounding = true;
        SetResourceReference(BackgroundProperty, "Orbit.Brush.Background");
        AutomationProperties.SetName(this, "KB - ORBIT");

        _root.Children.Add(_wallpaper);
        _root.Children.Add(_canvas);
        _root.Children.Add(_guides);
        _root.Children.Add(_empty);
        _root.Children.Add(_barHost);
        _root.Children.Add(_toastHost);

        _ghostPill = UiFactory.Button(Loc.T("ghost.restore"), () => _host.SetGhost(false), "Orbit.Button.Ghost", Glyphs.Ghost);
        _ghostPill.HorizontalAlignment = HorizontalAlignment.Right;
        _ghostPill.VerticalAlignment = VerticalAlignment.Top;
        _ghostPill.Margin = new Thickness(0, 12, 12, 0);
        _ghostPill.Opacity = 0.55;
        _ghostPill.Visibility = Visibility.Collapsed;
        _ghostPill.MouseEnter += (_, _) => _ghostPill.Opacity = 1;
        _ghostPill.MouseLeave += (_, _) => _ghostPill.Opacity = 0.55;
        _root.Children.Add(_ghostPill);

        if (IsPrimary)
        {
            _widgets = new WidgetSidebar(host);
            _root.Children.Add(_widgets);
        }

        Content = _root;
        _canvas.SizeChanged += (_, _) => { LayoutPanels(); };
        _canvas.Background = Brushes.Transparent;
        _canvas.MouseLeftButtonDown += Canvas_MouseDown;
        _canvas.MouseRightButtonUp += (_, e) => { if (ReferenceEquals(e.OriginalSource, _canvas)) { DesktopMenu(); e.Handled = true; } };
        _canvas.AllowDrop = true;
        _canvas.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link : DragDropEffects.None; e.Handled = true; };
        _canvas.Drop += Canvas_Drop;

        host.ActiveSpaceChanged += OnSpaceChanged;
        host.SpacesChanged += Rebuild;
        host.ConfigReplaced += Rebuild;
        host.AppearanceChanged += OnAppearanceChanged;
        host.WallpaperChanged += OnWallpaperChanged;
        host.GhostChanged += ApplyGhost;
        host.Toast += ShowToast;

        SourceInitialized += (_, _) =>
        {
            WindowBehaviors.MakeToolWindow(this);
            PlaceOnMonitor();
            WindowBehaviors.PinToBottom(this);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
        };
        PreviewKeyDown += OnKey;
        Rebuild();
    }

    /// <summary>Shows the layer again after a minimize, back at the bottom of the Z-order.</summary>
    public void ShowBehind()
    {
        Show();
        WindowBehaviors.PinToBottom(this);
        Motion.FadeIn(_root, 260);
    }

    // ------------------------------------------------------------------ monitor placement

    public void UpdateMonitor(MonitorInfo m)
    {
        _monitor = m;
        IsPrimary = m.IsPrimary;
        PlaceOnMonitor();
    }

    private void PlaceOnMonitor()
    {
        var h = new WindowInteropHelper(this).Handle;
        if (h == IntPtr.Zero) return;
        var r = _monitor.WorkAreaPx;
        NativeBridge.SetBounds(h, (int)r.X, (int)r.Y, (int)r.Width, (int)r.Height);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_DPICHANGED = 0x02E0;
        if (msg == WM_DPICHANGED)
        {
            // Keep covering the work area exactly; panel positions are re-clamped on SizeChanged.
            Dispatcher.BeginInvoke(PlaceOnMonitor, DispatcherPriority.Background);
        }
        return IntPtr.Zero;
    }

    // ------------------------------------------------------------------ IDesktopSurface

    public Rect Bounds => new(0, 0, Math.Max(1, _canvas.ActualWidth), Math.Max(1, _canvas.ActualHeight));
    public Size SurfaceSize => new(_canvas.ActualWidth, _canvas.ActualHeight);
    public ImageSource? BackdropImage => _backdrop;

    public IEnumerable<RectD> OtherPanelRects(OrbitPanel except) =>
        _panelViews.Where(p => p.Model != except).Select(p => new RectD(Canvas.GetLeft(p), Canvas.GetTop(p), p.ActualWidth, p.ActualHeight));

    public void ShowGuides(IReadOnlyList<Guide> guides)
    {
        _guides.Children.Clear();
        foreach (var g in guides)
        {
            var line = new Line { StrokeThickness = 1, StrokeDashArray = [4, 4], Opacity = 0.8 };
            line.SetResourceReference(Shape.StrokeProperty, "Orbit.Brush.Accent");
            if (g.Orientation == GuideOrientation.Vertical) { line.X1 = line.X2 = g.Position; line.Y1 = 0; line.Y2 = _canvas.ActualHeight; }
            else { line.Y1 = line.Y2 = g.Position; line.X1 = 0; line.X2 = _canvas.ActualWidth; }
            _guides.Children.Add(line);
        }
    }

    public void HideGuides() => _guides.Children.Clear();

    public void RemovePanel(OrbitPanel panel)
    {
        var space = SpaceForThisMonitor();
        if (space is null) return;
        var index = space.Panels.IndexOf(panel);
        space.Panels.Remove(panel);
        _host.Sound.Play(SoundEvents.PanelClose);
        RebuildPanels();
        _host.MarkDirty();
        _host.RefreshOrbitEntries();
        _host.ShowToast(Loc.T("toast.panelDeleted", panel.Title), () =>
        {
            space.Panels.Insert(Math.Min(index, space.Panels.Count), panel);
            RebuildPanels();
            _host.MarkDirty();
        });
    }

    public bool MoveItem(ItemDragPayload payload, OrbitPanel target, int index)
    {
        OrbitItem? item = null;
        if (payload.SourceId == "dock")
        {
            item = _host.Config.Dock.Items.FirstOrDefault(i => i.Id == payload.ItemId)?.Clone();
        }
        else
        {
            foreach (var p in _host.Config.Spaces.SelectMany(s => s.Panels))
            {
                var found = p.Items.FirstOrDefault(i => i.Id == payload.ItemId);
                if (found is null) continue;
                var oldIndex = p.Items.IndexOf(found);
                p.Items.Remove(found);
                if (p == target && oldIndex < index) index--;
                item = found;
                break;
            }
        }
        if (item is null) return false;
        target.Items.Insert(Math.Clamp(index, 0, target.Items.Count), item);
        if (target.Sort != SortMode.Manual) target.Sort = SortMode.Manual;
        RebuildPanels();
        _host.MarkDirty();
        return true;
    }

    // ------------------------------------------------------------------ building

    private OrbitSpace? SpaceForThisMonitor()
    {
        if (IsPrimary) return _host.ActiveSpace;
        return _host.Config.Spaces.FirstOrDefault(s => s.PreferredMonitor == _monitor.DeviceName);
    }

    private void Rebuild()
    {
        BuildBar();
        LoadWallpaper();
        RebuildPanels();
        ApplyGhost(_host.Ghost);
    }

    private void OnSpaceChanged()
    {
        BuildBar();
        LoadWallpaper();
        // Hatch transition: the old layout fades, the new one settles in.
        Motion.Animate(_canvas, OpacityProperty, null, 0, 90, Motion.Damped, () =>
        {
            RebuildPanels();
            Motion.Animate(_canvas, OpacityProperty, 0, 1, 200, Motion.Damped);
            Motion.Settle(_canvas, 0.985, 260);
        });
    }

    private void OnWallpaperChanged()
    {
        // Crossfade: the old image dims out, the new one fades in.
        Motion.Animate(_wallpaper, OpacityProperty, null, 0.25, 110, Motion.Damped, () =>
        {
            LoadWallpaper(force: true);
            Motion.Animate(_wallpaper, OpacityProperty, 0.25, 1, 320, Motion.Damped);
        });
    }

    private void OnAppearanceChanged()
    {
        LoadWallpaper(force: true);
        BuildBar();
        RebuildPanels();
    }

    public void RebuildPanels()
    {
        foreach (var v in _panelViews) v.ReleaseMedia();
        _canvas.Children.Clear();
        _panelViews.Clear();
        var space = SpaceForThisMonitor();
        if (space is null)
        {
            _empty.Visibility = Visibility.Collapsed;
            return;
        }
        foreach (var p in space.Panels)
        {
            var v = new PanelView(p, _host, this);
            _panelViews.Add(v);
            _canvas.Children.Add(v);
        }
        LayoutPanels();
        BuildEmptyState(space);
    }

    private void LayoutPanels()
    {
        if (_canvas.ActualWidth <= 0) return;
        foreach (var v in _panelViews)
        {
            v.ApplyGeometry(false);
            v.RefreshLock();
        }
    }

    private void BuildEmptyState(OrbitSpace space)
    {
        _empty.Children.Clear();
        _empty.Visibility = space.Panels.Count == 0 && IsPrimary && !_host.Ghost ? Visibility.Visible : Visibility.Collapsed;
        if (_empty.Visibility != Visibility.Visible) return;
        var card = new StackPanel { Width = 420 };
        var g = UiFactory.Glyph(space.Glyph, 30, "Orbit.Brush.Accent");
        g.Margin = new Thickness(0, 4, 0, 14);
        card.Children.Add(g);
        var title = UiFactory.Text(Loc.T("empty.title", space.Name), "Orbit.Text.Title");
        title.TextAlignment = TextAlignment.Center;
        card.Children.Add(title);
        var body = UiFactory.Text(Loc.T("empty.body"), "Orbit.Text.Secondary");
        body.TextAlignment = TextAlignment.Center;
        body.Margin = new Thickness(0, 8, 0, 20);
        card.Children.Add(body);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(UiFactory.Button(Loc.T("empty.newPanel"), () => NewPanel(), "Orbit.Button.Accent", Glyphs.Add));
        var org = UiFactory.Button(Loc.T("empty.organize"), () => App.Instance.OpenStudio("organize"), "", Glyphs.Organize);
        org.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(org);
        card.Children.Add(buttons);
        _empty.Children.Add(UiFactory.Card(card, new Thickness(32, 28, 32, 28)));
        Motion.SlideIn(_empty, 0, 12, 260);
    }

    public void NewPanel(Point? at = null)
    {
        var space = SpaceForThisMonitor();
        if (space is null) return;
        var name = OrbitDialog.Prompt(Loc.T("panel.newTitle"), Loc.T("panel.newBody"), Loc.T("panel.defaultName"));
        if (string.IsNullOrWhiteSpace(name)) return;
        var p = new OrbitPanel { Title = name, Width = 360, Height = 240 };
        var start = at ?? new Point(64, 112);
        var r = MagneticLayout.AvoidOverlap(new RectD(start.X, start.Y, p.Width, p.Height), OtherPanelRects(p).ToList(), new RectD(0, 0, Bounds.Width, Bounds.Height), 24);
        p.X = r.X;
        p.Y = r.Y;
        space.Panels.Add(p);
        _host.Sound.Play(SoundEvents.PanelOpen);
        RebuildPanels();
        var view = _panelViews.LastOrDefault();
        if (view is not null) Motion.Settle(view, 0.94, 260);
        _host.MarkDirty();
    }

    // ------------------------------------------------------------------ wallpaper and frosted backdrop

    private void LoadWallpaper(bool force = false)
    {
        var space = IsPrimary ? _host.ActiveSpace : SpaceForThisMonitor() ?? _host.ActiveSpace;
        var path = _host.WallpaperPath(space);
        if (!force && path == _wallpaperPath) return;
        _wallpaperPath = path;
        ReleaseVideoWallpaper();
        if (Orbit.Core.Media.MediaFiles.IsVideo(path))
        {
            LoadVideoWallpaper(path);
            foreach (var v in _panelViews) v.UpdateBackdrop();
            return;
        }
        try
        {
            var aspect = _monitor.WorkAreaPx.Width / Math.Max(1, _monitor.WorkAreaPx.Height);
            var full = Decode(path, (int)Math.Min(3840, Math.Max(1280, _monitor.WorkAreaPx.Width)));
            _wallpaper.Source = CropToAspect(full, aspect);
            if (_host.Effects.UseBlurredBackdrop)
            {
                var small = CropToAspect(Decode(path, 480), aspect);
                _backdrop = Blur(small, 6 + 18 * _host.Config.Appearance.Blur);
            }
            else
            {
                _backdrop = null;
            }
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            Log.Warn("Wallpaper could not be loaded: " + ex.Message);
            _wallpaper.Source = null;
            _backdrop = null;
        }
        foreach (var v in _panelViews) v.UpdateBackdrop();
    }

    // ------------------------------------------------------------------ animated (video) wallpaper per space

    private MediaElement? _videoWall;

    private void LoadVideoWallpaper(string path)
    {
        _wallpaper.Source = null;
        _backdrop = null; // panels fall back to their own material over a moving background
        try
        {
            _videoWall = new MediaElement
            {
                Source = new Uri(path),
                LoadedBehavior = MediaState.Manual,
                UnloadedBehavior = MediaState.Close,
                IsMuted = true,
                Volume = 0,
                Stretch = Stretch.UniformToFill,
                ScrubbingEnabled = true,
                IsHitTestVisible = false,
            };
            _videoWall.MediaEnded += (_, _) => { if (_videoWall is not null) { _videoWall.Position = TimeSpan.Zero; _videoWall.Play(); } };
            _videoWall.MediaFailed += (_, e) =>
            {
                Log.Warn("video wallpaper: " + e.ErrorException?.Message);
                _host.ShowToast(Loc.T("panel.bgVideoFailed"));
            };
            _root.Children.Insert(_root.Children.IndexOf(_wallpaper) + 1, _videoWall);
            _host.FullscreenChanged += OnFullscreenForVideo;
            _host.AppearanceChanged += UpdateVideoWallpaper;
            IsVisibleChanged += OnVisibleForVideo;
            UpdateVideoWallpaper();
            Motion.FadeIn(_videoWall, 320);
        }
        catch (Exception ex) when (ex is UriFormatException or InvalidOperationException or ArgumentException)
        {
            Log.Warn("video wallpaper: " + ex.Message);
            ReleaseVideoWallpaper();
        }
    }

    /// <summary>The loop plays only while the desktop can be seen and effects are allowed; otherwise it holds a frame.</summary>
    private void UpdateVideoWallpaper()
    {
        if (_videoWall is null) return;
        if (IsVisible && !_host.FullscreenActive && _host.Effects.AnimationsEnabled) _videoWall.Play();
        else _videoWall.Pause();
    }

    private void OnFullscreenForVideo(bool _) => Dispatcher.BeginInvoke(UpdateVideoWallpaper);
    private void OnVisibleForVideo(object sender, DependencyPropertyChangedEventArgs e) => UpdateVideoWallpaper();

    private void ReleaseVideoWallpaper()
    {
        if (_videoWall is null) return;
        _host.FullscreenChanged -= OnFullscreenForVideo;
        _host.AppearanceChanged -= UpdateVideoWallpaper;
        IsVisibleChanged -= OnVisibleForVideo;
        _videoWall.Stop();
        _videoWall.Close();
        _root.Children.Remove(_videoWall);
        _videoWall = null;
    }

    private void PickVideoWallpaper(OrbitSpace s)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("panel.bgVideoFilter") + "|" + Orbit.Core.Media.MediaFiles.DialogPattern(Orbit.Core.Media.MediaFiles.VideoExtensions) };
        if (dlg.ShowDialog() != true) return;
        _host.SetWallpaper(s, dlg.FileName);
        _host.Sound.Play(SoundEvents.Confirm);
    }

    private static BitmapSource Decode(string path, int width)
    {
        var b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad;
        b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        b.DecodePixelWidth = width;
        b.UriSource = new Uri(path);
        b.EndInit();
        b.Freeze();
        return b;
    }

    private static BitmapSource CropToAspect(BitmapSource src, double aspect)
    {
        var w = src.PixelWidth;
        var h = src.PixelHeight;
        var srcAspect = (double)w / h;
        Int32Rect rect = srcAspect > aspect
            ? new Int32Rect((int)((w - h * aspect) / 2), 0, (int)(h * aspect), h)
            : new Int32Rect(0, (int)((h - w / aspect) / 2), w, (int)(w / aspect));
        var c = new CroppedBitmap(src, rect);
        c.Freeze();
        return c;
    }

    /// <summary>One-off blur of a small wallpaper copy. Panels sample it as a static brush: frosted glass with zero per-frame cost.</summary>
    private static BitmapSource Blur(BitmapSource src, double radius)
    {
        var w = src.PixelWidth;
        var h = src.PixelHeight;
        var pad = (int)radius * 2;
        var dv = new DrawingVisual { Effect = new BlurEffect { Radius = radius, KernelType = KernelType.Gaussian, RenderingBias = RenderingBias.Quality } };
        using (var dc = dv.RenderOpen())
        {
            // Draw slightly oversized so the blur does not darken the edges.
            dc.DrawImage(src, new Rect(-pad, -pad, w + 2 * pad, h + 2 * pad));
        }
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    // ------------------------------------------------------------------ spaces bar

    private void BuildBar()
    {
        _barHost.Child = null;
        if (!IsPrimary) return;
        var placement = _host.Config.Appearance.TabPlacement;
        var vertical = placement != TabPlacement.Top;

        var tabs = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
        foreach (var s in _host.Config.Spaces.Where(s => !s.Hidden))
        {
            var space = s;
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(UiFactory.Glyph(s.Glyph, 13));
            if (!vertical || true)
            {
                var label = new TextBlock { Text = s.Name, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                content.Children.Add(label);
            }
            var chevron = new Border { Background = Brushes.Transparent, Padding = new Thickness(6, 2, 0, 2), Margin = new Thickness(4, 0, -6, 0), Cursor = Cursors.Hand, ToolTip = Loc.T("space.dropdown") };
            var chevronGlyph = UiFactory.Glyph(Glyphs.Chevron, 9, "Orbit.Brush.TextSecondary");
            chevronGlyph.RenderTransformOrigin = new Point(0.5, 0.5);
            chevronGlyph.RenderTransform = new RotateTransform(0);
            chevron.Child = chevronGlyph;
            chevron.MouseEnter += (_, _) => chevronGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.Accent");
            chevron.MouseLeave += (_, _) => chevronGlyph.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.TextSecondary");
            content.Children.Add(chevron);
            var tab = new RadioButton { Content = content, GroupName = "spaces", IsChecked = s.Id == _host.Config.ActiveSpaceId, Margin = new Thickness(2, 0, 2, 0) };
            chevron.PreviewMouseLeftButtonDown += (_, e) => { e.Handled = true; SpaceDropdown(space, tab, chevronGlyph); };
            tab.Style = UiFactory.S("Orbit.Tab");
            if (vertical)
            {
                tab.HorizontalContentAlignment = HorizontalAlignment.Left;
                tab.Margin = new Thickness(0, 2, 0, 2);
            }
            AutomationProperties.SetName(tab, s.Name);
            tab.Checked += (_, _) => _host.SwitchSpace(space);
            tab.MouseEnter += (_, _) => _host.Sound.Play(SoundEvents.Hover);
            tab.ContextMenu = SpaceMenu(space);
            tabs.Children.Add(tab);
        }
        var add = UiFactory.IconButton(Glyphs.Add, Loc.T("space.new"), AddSpace, 30);
        add.Margin = new Thickness(4, 0, 0, 0);
        tabs.Children.Add(add);

        var scroll = new ScrollViewer
        {
            Content = tabs,
            HorizontalScrollBarVisibility = vertical ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = vertical ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled,
            Focusable = false,
            VerticalAlignment = vertical ? VerticalAlignment.Top : VerticalAlignment.Center,
        };
        // Mouse wheel scrolls a long horizontal tab strip.
        scroll.PreviewMouseWheel += (_, e) =>
        {
            if (!vertical) { scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta / 2.0); e.Handled = true; }
        };

        var brand = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), Padding = new Thickness(8, 4, 12, 4), ToolTip = "KB - ORBIT" };
        var brandContent = new StackPanel { Orientation = Orientation.Horizontal };
        brandContent.Children.Add(UiFactory.Logo(22));
        var brandText = UiFactory.Text("ORBIT", "Orbit.Text.Subtitle");
        brandText.Margin = new Thickness(9, 0, 0, 0);
        brandText.VerticalAlignment = VerticalAlignment.Center;
        brandText.FontSize = 13;
        if (!vertical) brandContent.Children.Add(brandText);
        brand.Content = brandContent;
        brand.Click += (_, _) => OrbitMenu(brand);

        var actions = new StackPanel { Orientation = vertical ? Orientation.Vertical : Orientation.Horizontal };
        actions.Children.Add(UiFactory.IconButton(Glyphs.Search, Loc.T("bar.command") + "  (" + _host.Config.Hotkeys.Command + ")", () => App.Instance.OpenCommand()));
        actions.Children.Add(UiFactory.IconButton(Glyphs.Add, Loc.T("bar.newPanel"), () => NewPanel()));
        var lockBtn = UiFactory.IconButton(_host.Config.Layout.LayoutLocked ? Glyphs.Lock : Glyphs.Unlock, Loc.T(_host.Config.Layout.LayoutLocked ? "bar.unlockLayout" : "bar.lockLayout"), ToggleLayoutLock);
        actions.Children.Add(lockBtn);
        actions.Children.Add(UiFactory.IconButton(Glyphs.Ghost, Loc.T("bar.ghost") + "  (" + _host.Config.Hotkeys.Ghost + ")", () => _host.ToggleGhost()));
        actions.Children.Add(UiFactory.IconButton(Glyphs.Widgets, Loc.T("bar.widgets"), () => _widgets?.Toggle()));
        var browserBtn = UiFactory.IconButton(Glyphs.Globe, Loc.T("bar.browser"), () => BrowserLauncher.Open(false));
        var browserMenu = new ContextMenu();
        browserMenu.Items.Add(UiFactory.Menu(Loc.T("browser.newWindow"), () => BrowserLauncher.Open(false), Glyphs.Globe));
        browserMenu.Items.Add(UiFactory.Menu(Loc.T("browser.private"), () => BrowserLauncher.Open(true), Glyphs.Private));
        browserMenu.Items.Add(UiFactory.Menu(Loc.T("browser.openUrl"), () =>
        {
            var text = OrbitDialog.Prompt(Loc.T("browser.openUrl"), Loc.T("browser.openUrlBody"), "https://");
            if (text is null) return;
            var url = BrowserLauncher.NormalizeUrl(text);
            if (url is null) { _host.ShowToast(Loc.T("browser.badUrl")); return; }
            BrowserLauncher.OpenUrl(url);
        }, Glyphs.Link));
        browserBtn.ContextMenu = browserMenu;
        actions.Children.Add(browserBtn);
        actions.Children.Add(UiFactory.IconButton(Glyphs.Music, "ORBIT Music", () => App.Instance.OpenMusic()));
        actions.Children.Add(UiFactory.IconButton(Glyphs.Settings, "ORBIT Studio", () => App.Instance.OpenStudio()));
        Button? wallBtn = null;
        wallBtn = UiFactory.IconButton(Glyphs.Palette, Loc.T("bar.wallpapers"), () => WallpaperFlyout.Show(_host, wallBtn!, s => PickWallpaper(s), s => PickVideoWallpaper(s)));
        actions.Children.Insert(actions.Children.Count - 1, wallBtn);
        var minBtn = UiFactory.IconButton(Glyphs.Minimize, Loc.T("bar.minimize"), () => App.Instance.MinimizeOrbit());
        actions.Children.Add(minBtn);
        Button? powerBtn = null;
        powerBtn = UiFactory.IconButton(Glyphs.Power, Loc.T("bar.power"), () =>
        {
            var pm = new ContextMenu { PlacementTarget = powerBtn, Placement = PlacementMode.Bottom };
            pm.Items.Add(UiFactory.Menu(Loc.T("power.exit"), App.Instance.ExitOrbit, Glyphs.Power, _host.Config.Hotkeys.EmergencyExit));
            pm.Items.Add(UiFactory.Menu(Loc.T("power.restart"), () => App.Instance.Restart(null), Glyphs.Redo));
            pm.Items.Add(UiFactory.Menu(Loc.T("bar.minimize"), App.Instance.MinimizeOrbit, Glyphs.Minimize));
            pm.IsOpen = true;
        });
        powerBtn.SetResourceReference(ForegroundProperty, "Orbit.Brush.Error");
        actions.Children.Add(powerBtn);
        if (_host.StudioSilenceActive)
        {
            var chip = new Border { Style = UiFactory.S("Orbit.Chip"), Margin = new Thickness(6, 0, 6, 0), ToolTip = Loc.T("silence.activeTip", _host.StudioSilence.ActiveProcess ?? "") };
            var chipContent = new StackPanel { Orientation = Orientation.Horizontal };
            chipContent.Children.Add(UiFactory.Glyph(Glyphs.Music, 11, "Orbit.Brush.Accent"));
            chipContent.Children.Add(new TextBlock { Text = "Studio Silence", Margin = new Thickness(6, 0, 0, 0), FontSize = 11 });
            chip.Child = chipContent;
            actions.Children.Insert(0, chip);
        }

        var grid = new DockPanel { Margin = vertical ? new Thickness(6, 10, 6, 10) : new Thickness(6, 4, 6, 4), LastChildFill = true };
        DockPanel.SetDock(brand, vertical ? Dock.Top : Dock.Left);
        DockPanel.SetDock(actions, vertical ? Dock.Bottom : Dock.Right);
        grid.Children.Add(brand);
        grid.Children.Add(actions);
        var sep = new Border { Width = vertical ? double.NaN : 1, Height = vertical ? 1 : 20, Margin = vertical ? new Thickness(6, 8, 6, 8) : new Thickness(4, 0, 8, 0), Opacity = 0.7 };
        sep.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Border");
        DockPanel.SetDock(sep, vertical ? Dock.Top : Dock.Left);
        grid.Children.Insert(1, sep);
        grid.Children.Add(scroll);

        // Neon edge: a thin lit gradient along the bar's inner edge.
        var barGrid = new Grid();
        barGrid.Children.Add(grid);
        var edge = vertical
            ? new Border { Width = 2, HorizontalAlignment = placement == TabPlacement.Left ? HorizontalAlignment.Right : HorizontalAlignment.Left, Margin = new Thickness(0, 24, 0, 24), IsHitTestVisible = false }
            : new Border { Height = 2, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(28, 0, 28, 0), IsHitTestVisible = false };
        edge.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.NeonGradient");
        edge.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        edge.CornerRadius = new CornerRadius(1);
        edge.Opacity = 0.9;
        barGrid.Children.Add(edge);
        brandText.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.NeonGradient");
        brandText.FontWeight = FontWeights.SemiBold;
        var bar = UiFactory.Card(barGrid, new Thickness(0));
        bar.SetResourceReference(ContentControl.ForegroundProperty, "Orbit.Brush.TextPrimary");
        if (vertical)
        {
            bar.Width = 210;
            bar.Margin = new Thickness(placement == TabPlacement.Left ? 14 : 0, 14, placement == TabPlacement.Right ? 14 : 0, 14);
            bar.HorizontalAlignment = placement == TabPlacement.Left ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            bar.VerticalAlignment = VerticalAlignment.Stretch;
        }
        else
        {
            bar.Height = 50;
            bar.Margin = new Thickness(18, 14, 18, 0);
            bar.VerticalAlignment = VerticalAlignment.Top;
            bar.HorizontalAlignment = HorizontalAlignment.Stretch;
        }
        // Keep panels clear of a vertical bar: the canvas (and the snap guides) start beside it.
        var inset = vertical ? 210 + 14 + 10 : 0;
        var canvasMargin = new Thickness(placement == TabPlacement.Left ? inset : 0, 0, placement == TabPlacement.Right ? inset : 0, 0);
        _canvas.Margin = canvasMargin;
        _guides.Margin = canvasMargin;
        _barHost.Child = bar;
        _barHost.HorizontalAlignment = bar.HorizontalAlignment;
        _barHost.VerticalAlignment = bar.VerticalAlignment;
        _barHost.Visibility = _host.Ghost && _host.Config.Ghost.HideTabs ? Visibility.Collapsed : Visibility.Visible;
    }

    private Popup? _spaceDrop;

    /// <summary>Drop-down under a space tab: its panels (with item counts), plus quick actions for that space.</summary>
    private void SpaceDropdown(OrbitSpace space, FrameworkElement anchor, TextBlock chevron)
    {
        if (_spaceDrop is { IsOpen: true }) { _spaceDrop.IsOpen = false; return; }
        var vertical = _host.Config.Appearance.TabPlacement != TabPlacement.Top;
        var popup = new Popup { PlacementTarget = anchor, Placement = vertical ? PlacementMode.Right : PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true, VerticalOffset = vertical ? 0 : 6, HorizontalOffset = vertical ? 8 : -8 };
        var list = new StackPanel { Width = 300 };
        var head = new DockPanel { Margin = new Thickness(4, 0, 4, 8) };
        var g = UiFactory.Glyph(space.Glyph, 15, "Orbit.Brush.Accent");
        g.Margin = new Thickness(0, 0, 10, 0);
        head.Children.Add(g);
        head.Children.Add(UiFactory.Text(space.Name, "Orbit.Text.Subtitle"));
        list.Children.Add(head);
        var line = new Border { Height = 1.5, Margin = new Thickness(4, 0, 4, 6) };
        line.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.PanelLine0");
        list.Children.Add(line);

        if (space.Panels.Count == 0)
        {
            var none = UiFactory.Text(Loc.T("space.dropdownEmpty"), "Orbit.Text.Caption");
            none.Margin = new Thickness(6, 4, 6, 8);
            list.Children.Add(none);
        }
        var i = 0;
        foreach (var p in space.Panels)
        {
            var panel = p;
            var row = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 1, 0, 1) };
            var rc = new DockPanel();
            var count = UiFactory.Text(panel.Items.Count.ToString(System.Globalization.CultureInfo.CurrentCulture), "Orbit.Text.Caption");
            var pill = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(7, 1, 7, 1), Child = count, VerticalAlignment = VerticalAlignment.Center };
            pill.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.AccentSoft");
            DockPanel.SetDock(pill, Dock.Right);
            rc.Children.Add(pill);
            var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            dot.SetResourceReference(Border.BackgroundProperty, (i % 3) switch { 0 => "Orbit.Brush.Accent", 1 => "Orbit.Brush.Accent2", _ => "Orbit.Brush.Highlight" });
            rc.Children.Add(dot);
            rc.Children.Add(new TextBlock { Text = panel.Title, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            row.Content = rc;
            row.Click += (_, _) =>
            {
                popup.IsOpen = false;
                _host.SwitchSpace(space);
                if (panel.Collapsed) { panel.Collapsed = false; RebuildPanels(); }
                var view = _panelViews.FirstOrDefault(v => v.Model.Id == panel.Id);
                if (view is not null) Motion.Settle(view, 0.95, 280);
            };
            list.Children.Add(row);
            Motion.SlideIn(row, 0, -8, 170 + i * 35);
            i++;
        }
        var actions = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        var open = UiFactory.Button(Loc.T("space.dropdownOpen"), () => { popup.IsOpen = false; _host.SwitchSpace(space); }, "Orbit.Button.Accent", Glyphs.Forward);
        actions.Children.Add(open);
        var add = UiFactory.Button(Loc.T("bar.newPanel"), () => { popup.IsOpen = false; _host.SwitchSpace(space); Dispatcher.BeginInvoke(() => NewPanel()); }, "Orbit.Button.Ghost", Glyphs.Add);
        add.Margin = new Thickness(6, 0, 0, 0);
        actions.Children.Add(add);
        list.Children.Add(actions);

        var card = UiFactory.Card(list, new Thickness(12, 12, 12, 12));
        card.Margin = new Thickness(12);
        popup.Child = card;
        popup.Closed += (_, _) => Motion.Animate(chevron.RenderTransform, RotateTransform.AngleProperty, null, 0, 160, Motion.Damped);
        Motion.Animate(chevron.RenderTransform, RotateTransform.AngleProperty, null, 180, 200, Motion.Damped);
        _spaceDrop = popup;
        _host.Sound.Play(SoundEvents.TabOpen);
        popup.IsOpen = true;
        WallpaperFlyout.DropIn(card);
    }

    private ContextMenu SpaceMenu(OrbitSpace s)
    {
        var m = new ContextMenu();
        m.Opened += (_, _) =>
        {
            m.Items.Clear();
            m.Items.Add(UiFactory.Menu(Loc.T("space.rename"), () =>
            {
                var n = OrbitDialog.Prompt(Loc.T("space.rename"), string.Empty, s.Name);
                if (!string.IsNullOrWhiteSpace(n)) { s.Name = n; _host.NotifySpacesChanged(); }
            }, Glyphs.Edit));
            m.Items.Add(UiFactory.Menu(Loc.T("space.duplicate"), () =>
            {
                var i = _host.Config.Spaces.IndexOf(s);
                _host.Config.Spaces.Insert(i + 1, s.Duplicate(s.Name + " 2"));
                _host.NotifySpacesChanged();
            }, Glyphs.Copy));
            m.Items.Add(UiFactory.Menu(Loc.T("space.moveLeft"), () => MoveSpace(s, -1), Glyphs.Back));
            m.Items.Add(UiFactory.Menu(Loc.T("space.moveRight"), () => MoveSpace(s, 1), Glyphs.Forward));
            var theme = new MenuItem { Header = Loc.T("space.theme"), Icon = UiFactory.Glyph(Glyphs.Palette, 13, "Orbit.Brush.TextSecondary") };
            theme.Items.Add(UiFactory.Menu(Loc.T("space.themeGlobal"), () => { s.ThemeId = null; s.Wallpaper = null; _host.ApplyAppearance(); _host.MarkDirty(); }, null, null, s.ThemeId is null));
            foreach (var t in _host.Themes.Ordered())
            {
                var tid = t.Id;
                theme.Items.Add(UiFactory.Menu(t.Name, () => { s.ThemeId = tid; s.Wallpaper = null; _host.ApplyAppearance(); _host.Sound.Play(SoundEvents.ThemeChange); _host.MarkDirty(); }, null, null, s.ThemeId == tid));
            }
            m.Items.Add(theme);
            m.Items.Add(UiFactory.Menu(Loc.T("space.wallpaper"), () => PickWallpaper(s), ""));
            if (s.Wallpaper is not null)
            {
                m.Items.Add(UiFactory.Menu(Loc.T("space.wallpaperReset"), () => { s.Wallpaper = null; LoadWallpaper(true); _host.MarkDirty(); }, Glyphs.Undo));
            }
            m.Items.Add(new Separator());
            m.Items.Add(UiFactory.Menu(Loc.T("space.hide"), () =>
            {
                if (_host.Config.Spaces.Count(x => !x.Hidden) <= 1) { _host.ShowToast(Loc.T("toast.lastSpace")); return; }
                s.Hidden = true;
                if (s.Id == _host.Config.ActiveSpaceId) _host.SwitchRelative(1);
                _host.NotifySpacesChanged();
            }, ""));
            m.Items.Add(UiFactory.Menu(Loc.T("space.delete"), () =>
            {
                if (_host.Config.Spaces.Count <= 1) { _host.ShowToast(Loc.T("toast.lastSpace")); return; }
                if (!OrbitDialog.Confirm(Loc.T("space.deleteTitle"), Loc.T("space.deleteBody", s.Name, s.Panels.Count), Loc.T("space.delete"), danger: true)) return;
                var idx = _host.Config.Spaces.IndexOf(s);
                if (s.Id == _host.Config.ActiveSpaceId) _host.SwitchRelative(1);
                _host.Config.Spaces.Remove(s);
                _host.NotifySpacesChanged();
                _host.ShowToast(Loc.T("toast.spaceDeleted", s.Name), () => { _host.Config.Spaces.Insert(Math.Min(idx, _host.Config.Spaces.Count), s); _host.NotifySpacesChanged(); });
            }, Glyphs.Delete));
        };
        m.Items.Add(new MenuItem()); // placeholder so the menu opens
        return m;
    }

    private void PickWallpaper(OrbitSpace s)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("space.wallpaperFilter") + "|*.jpg;*.jpeg;*.png;*.bmp" };
        if (dlg.ShowDialog() != true) return;
        if (new FileInfo(dlg.FileName).Length > 64 * 1024 * 1024) { _host.ShowToast(Loc.T("toast.fileTooLarge")); return; }
        _host.SetWallpaper(s, dlg.FileName);
    }

    private void MoveSpace(OrbitSpace s, int delta)
    {
        var list = _host.Config.Spaces;
        var i = list.IndexOf(s);
        var j = Math.Clamp(i + delta, 0, list.Count - 1);
        if (i == j) return;
        list.RemoveAt(i);
        list.Insert(j, s);
        _host.NotifySpacesChanged();
    }

    private void AddSpace()
    {
        var name = OrbitDialog.Prompt(Loc.T("space.new"), Loc.T("space.newBody"), Loc.T("space.defaultName"));
        if (string.IsNullOrWhiteSpace(name)) return;
        var s = new OrbitSpace { Name = name };
        _host.Config.Spaces.Add(s);
        _host.NotifySpacesChanged();
        _host.SwitchSpace(s);
        _host.Sound.Play(SoundEvents.TabOpen);
    }

    private void ToggleLayoutLock()
    {
        _host.Config.Layout.LayoutLocked = !_host.Config.Layout.LayoutLocked;
        _host.Sound.Play(_host.Config.Layout.LayoutLocked ? SoundEvents.Lock : SoundEvents.Unlock);
        _host.ShowToast(Loc.T(_host.Config.Layout.LayoutLocked ? "toast.layoutLocked" : "toast.layoutUnlocked"));
        BuildBar();
        foreach (var v in _panelViews) v.RefreshLock();
        _host.MarkDirty();
    }

    private void OrbitMenu(FrameworkElement anchor)
    {
        var m = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };
        m.Items.Add(UiFactory.Menu("ORBIT Command", () => App.Instance.OpenCommand(), Glyphs.Search, _host.Config.Hotkeys.Command));
        m.Items.Add(UiFactory.Menu("ORBIT Studio", () => App.Instance.OpenStudio(), Glyphs.Settings, _host.Config.Hotkeys.Studio));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.organize"), () => App.Instance.OpenStudio("organize"), Glyphs.Organize));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.capsule"), () => App.Instance.QuickCapsule(), Glyphs.Save));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.gallery"), () => new GalleryWindow(_host).Show(), Glyphs.Palette));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T(_host.Config.Sound.Enabled ? "menu.mute" : "menu.unmute"), App.Instance.ToggleMute, _host.Config.Sound.Enabled ? Glyphs.Mute : Glyphs.Volume));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.ghost"), () => _host.ToggleGhost(), Glyphs.Ghost, _host.Config.Hotkeys.Ghost));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("menu.exit"), App.Instance.ExitOrbit, Glyphs.Power, _host.Config.Hotkeys.EmergencyExit));
        m.IsOpen = true;
    }

    private void DesktopMenu()
    {
        var pos = Mouse.GetPosition(_canvas);
        var m = new ContextMenu { PlacementTarget = _canvas };
        if (IsPrimary || SpaceForThisMonitor() is not null)
        {
            m.Items.Add(UiFactory.Menu(Loc.T("bar.newPanel"), () => NewPanel(pos), Glyphs.Add, "Ctrl+N"));
            m.Items.Add(UiFactory.Menu(Loc.T("desktop.distribute"), Distribute, Glyphs.Grid));
        }
        m.Items.Add(UiFactory.Menu(Loc.T("menu.organize"), () => App.Instance.OpenStudio("organize"), Glyphs.Organize));
        m.Items.Add(new Separator());
        var theme = new MenuItem { Header = Loc.T("desktop.theme"), Icon = UiFactory.Glyph(Glyphs.Palette, 13, "Orbit.Brush.TextSecondary") };
        foreach (var t in _host.Themes.Ordered())
        {
            var tid = t.Id;
            theme.Items.Add(UiFactory.Menu(t.Name, () => App.Instance.SetTheme(tid), null, null, _host.Config.Appearance.ThemeId == tid));
        }
        m.Items.Add(theme);
        m.Items.Add(UiFactory.Menu(Loc.T(_host.Config.Layout.LayoutLocked ? "bar.unlockLayout" : "bar.lockLayout"), ToggleLayoutLock, _host.Config.Layout.LayoutLocked ? Glyphs.Unlock : Glyphs.Lock));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.ghost"), () => _host.ToggleGhost(), Glyphs.Ghost));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu("ORBIT Command", () => App.Instance.OpenCommand(), Glyphs.Search));
        m.Items.Add(UiFactory.Menu("ORBIT Studio", () => App.Instance.OpenStudio(), Glyphs.Settings));
        m.IsOpen = true;
    }

    private void Distribute()
    {
        var space = SpaceForThisMonitor();
        if (space is null || space.Panels.Count == 0) return;
        var top = IsPrimary && _host.Config.Appearance.TabPlacement == TabPlacement.Top ? 80 : 16;
        var bounds = new RectD(0, top, Bounds.Width, Bounds.Height - top - 100);
        var rects = MagneticLayout.Distribute(space.Panels.Select(p => new RectD(p.X, p.Y, p.Width, p.Height)).ToList(), bounds, 24);
        for (var i = 0; i < rects.Count; i++)
        {
            space.Panels[i].X = rects[i].X;
            space.Panels[i].Y = rects[i].Y;
        }
        foreach (var v in _panelViews) v.ApplyGeometry(true);
        _host.MarkDirty();
    }

    // ------------------------------------------------------------------ input

    private void Canvas_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, _canvas)) return;
        if (e.ClickCount == 2 && _host.Config.Ghost.DoubleClickToggle)
        {
            _host.ToggleGhost();
            e.Handled = true;
        }
    }

    private void Canvas_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files || files.Length == 0) return;
        var pos = e.GetPosition(_canvas);
        var space = SpaceForThisMonitor();
        if (space is null) return;
        // Dropping onto the empty desktop creates a new panel holding references to the dropped items.
        var p = new OrbitPanel { Title = Loc.T("panel.defaultName"), X = pos.X, Y = pos.Y, Width = 360, Height = 240 };
        foreach (var f in files.Take(200)) p.Items.Add(ShellLauncher.ItemFromTarget(f));
        space.Panels.Add(p);
        _host.Sound.Play(SoundEvents.PanelOpen);
        RebuildPanels();
        _host.MarkDirty();
        _host.RefreshOrbitEntries();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (!IsPrimary) return;
        var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
        if (ctrl && e.Key == Key.N) { NewPanel(); e.Handled = true; }
        else if (ctrl && e.Key == Key.Tab) { _host.SwitchRelative(Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? -1 : 1); e.Handled = true; }
        else if (ctrl && e.Key >= Key.D1 && e.Key <= Key.D9)
        {
            var visible = _host.Config.Spaces.Where(s => !s.Hidden).ToList();
            var i = e.Key - Key.D1;
            if (i < visible.Count) _host.SwitchSpace(visible[i]);
            e.Handled = true;
        }
    }

    // ------------------------------------------------------------------ ghost & toasts

    private void ApplyGhost(bool on)
    {
        var g = _host.Config.Ghost;
        void Set(UIElement e, bool hide)
        {
            if (hide && on) Motion.FadeOut(e, 160);
            else if (e.Visibility != Visibility.Visible || e.Opacity < 1) Motion.FadeIn(e, 200);
        }
        Set(_canvas, g.HidePanels);
        if (IsPrimary)
        {
            Set(_barHost, g.HideTabs);
            if (_widgets is not null) Set(_widgets, g.HideWidgets);
            _ghostPill.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            if (on) _empty.Visibility = Visibility.Collapsed;
            else if (SpaceForThisMonitor() is { } s) BuildEmptyState(s);
        }
    }

    private void ShowToast(string message, Action? undo)
    {
        if (!IsPrimary) return;
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(UiFactory.Glyph(Glyphs.Info, 14, "Orbit.Brush.Accent"));
        var text = UiFactory.Text(message);
        text.Margin = new Thickness(10, 0, 0, 0);
        text.VerticalAlignment = VerticalAlignment.Center;
        text.MaxWidth = 520;
        row.Children.Add(text);
        ContentControl? card = null;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(undo is null ? 4 : 7) };
        void Close()
        {
            timer.Stop();
            if (card is not null) Motion.SlideOut(card, 0, 10, 160, () => _toastHost.Children.Remove(card));
        }
        if (undo is not null)
        {
            var b = UiFactory.Button(Loc.T("common.undo"), () => { undo(); Close(); }, "Orbit.Button.Ghost");
            b.Margin = new Thickness(14, 0, 0, 0);
            b.Padding = new Thickness(10, 4, 10, 4);
            b.SetResourceReference(ForegroundProperty, "Orbit.Brush.Accent");
            row.Children.Add(b);
        }
        card = UiFactory.Card(row, new Thickness(16, 10, 12, 10));
        card.Margin = new Thickness(0, 6, 0, 0);
        AutomationProperties.SetLiveSetting(card, AutomationLiveSetting.Polite);
        while (_toastHost.Children.Count >= 3) _toastHost.Children.RemoveAt(0);
        _toastHost.Children.Add(card);
        Motion.SlideIn(card, 0, 14, 220);
        timer.Tick += (_, _) => Close();
        timer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _host.ActiveSpaceChanged -= OnSpaceChanged;
        _host.SpacesChanged -= Rebuild;
        _host.ConfigReplaced -= Rebuild;
        _host.AppearanceChanged -= OnAppearanceChanged;
        _host.WallpaperChanged -= OnWallpaperChanged;
        foreach (var v in _panelViews) v.ReleaseMedia();
        ReleaseVideoWallpaper();
        _host.GhostChanged -= ApplyGhost;
        _host.Toast -= ShowToast;
        _widgets?.Dispose();
        base.OnClosed(e);
    }

    /// <summary>For snapshot rendering: detach and return the visual root.</summary>
    public FrameworkElement DetachRoot()
    {
        Content = null;
        return _root;
    }

    public void OpenWidgets() => _widgets?.Toggle(true);
}

internal static class NativeBridge
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    public static void SetBounds(IntPtr h, int x, int y, int w, int hgt) =>
        SetWindowPos(h, new IntPtr(1), x, y, w, hgt, 0x0010 /* SWP_NOACTIVATE */);
}
