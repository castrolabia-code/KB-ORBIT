using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Orbit.App.Services;
using Orbit.App.ViewModels;
using Orbit.Audio;
using Orbit.Core.Layout;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Search;
using Orbit.Core.Services;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

public interface IDesktopSurface
{
    Rect Bounds { get; }
    IEnumerable<RectD> OtherPanelRects(OrbitPanel except);
    void ShowGuides(IReadOnlyList<Guide> guides);
    void HideGuides();
    ImageSource? BackdropImage { get; }
    Size SurfaceSize { get; }
    void RemovePanel(OrbitPanel panel);
    void RebuildPanels();
    bool MoveItem(ItemDragPayload payload, OrbitPanel target, int index);
}

/// <summary>ORBIT Panel: a material container of references with drag, resize, collapse, sort and lock.</summary>
public sealed class PanelView : Grid
{
    private const double HeaderHeight = 40;
    private readonly OrbitHost _host;
    private readonly IDesktopSurface _surface;
    private readonly WrapPanel _items = new();
    private readonly Border _backdrop = new();
    private readonly ImageBrush _backdropBrush = new() { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.RelativeToBoundingBox };
    private readonly ScrollViewer _scroll;
    private readonly TextBlock _title;
    private readonly TextBlock _count;
    private readonly TextBlock _lockGlyph;
    private readonly Button _collapseButton;
    private readonly Border _rim;
    private readonly Grid _media = new() { IsHitTestVisible = false };
    private MediaElement? _video;
    private readonly TranslateTransform _lift = new();
    private readonly StackPanel _quick = new() { Margin = new Thickness(10, 8, 10, 2) };
    private TextBox? _quickBox;
    private Point _dragStart;
    private Point _panelStart;
    private bool _moving;
    private bool _resizing;
    private Size _sizeStart;

    public OrbitPanel Model { get; }

    public PanelView(OrbitPanel model, OrbitHost host, IDesktopSurface surface)
    {
        Model = model;
        _host = host;
        _surface = surface;
        AllowDrop = true;
        Focusable = false;
        AutomationProperties.SetName(this, model.Title);
        Opacity = model.Opacity;

        // Layer 0: cast shadow plate; 1: frosted backdrop; 2: material; 3: sheen; 4: rim; 5: content.
        var shadow = new Border { Margin = new Thickness(1) };
        shadow.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.ShadowPlate");
        shadow.SetResourceReference(EffectProperty, "Orbit.Effect.Shadow");
        Children.Add(shadow);
        _backdrop.Background = _backdropBrush;
        Children.Add(_backdrop);
        var material = new Border();
        material.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.SurfaceMaterial");
        Children.Add(material);
        Children.Add(_media);
        _media.SizeChanged += (_, _) => ClipMedia();
        LoadPersonalBackground();
        var sheen = new Border { IsHitTestVisible = false };
        sheen.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.SurfaceSheen");
        Children.Add(sheen);
        var rim = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
        rim.SetResourceReference(Border.BorderBrushProperty, "Orbit.Brush.NeonRim");
        _rim = rim;
        var hue = (int)((uint)model.Id.GetHashCode(StringComparison.Ordinal) % 3);
        var wash = new Border { Height = HeaderHeight + 18, VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false };
        if (model.Accent is not null)
        {
            var c = ThemeManager.ToColor(model.Accent);
            wash.Background = new LinearGradientBrush(Color.FromArgb(90, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B), 0);
        }
        else
        {
            wash.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.PanelWash" + hue);
        }
        wash.SetResourceReference(Border.CornerRadiusProperty, "Orbit.Radius");
        Children.Add(wash);
        Children.Add(rim);
        if (model.Accent is not null)
        {
            var stripe = new Border { Height = 2, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(18, 0, 18, 0), CornerRadius = new CornerRadius(1), Background = new SolidColorBrush(ThemeManager.ToColor(model.Accent)) };
            Children.Add(stripe);
        }
        foreach (var b in new[] { shadow, _backdrop, material, sheen, rim })
        {
            b.SetResourceReference(Border.CornerRadiusProperty, "Orbit.Radius");
        }

        var content = new DockPanel();
        // Header
        var header = new DockPanel { Height = HeaderHeight, Background = Brushes.Transparent, Margin = new Thickness(14, 0, 6, 0), Cursor = Cursors.SizeAll };
        DockPanel.SetDock(header, Dock.Top);
        var glyph = UiFactory.Glyph(model.Glyph ?? Glyphs.Space, 13, "Orbit.Brush.Accent");
        glyph.Margin = new Thickness(0, 0, 10, 0);
        DockPanel.SetDock(glyph, Dock.Left);
        header.Children.Add(glyph);

        var menuButton = UiFactory.IconButton(Glyphs.More, Loc.T("panel.menu"), OpenMenu, 28);
        DockPanel.SetDock(menuButton, Dock.Right);
        header.Children.Add(menuButton);
        var addButton = UiFactory.IconButton(Glyphs.Search, Loc.T("panel.quickAdd"), ToggleQuickAdd, 28);
        DockPanel.SetDock(addButton, Dock.Right);
        header.Children.Add(addButton);
        _collapseButton = UiFactory.IconButton(model.Collapsed ? Glyphs.Expand : Glyphs.Collapse, Loc.T(model.Collapsed ? "panel.expand" : "panel.collapse"), ToggleCollapse, 28);
        DockPanel.SetDock(_collapseButton, Dock.Right);
        header.Children.Add(_collapseButton);
        _lockGlyph = UiFactory.Glyph(Glyphs.Lock, 11, "Orbit.Brush.TextSecondary");
        _lockGlyph.Margin = new Thickness(6, 0, 4, 0);
        _lockGlyph.ToolTip = Loc.T("panel.locked");
        DockPanel.SetDock(_lockGlyph, Dock.Right);
        header.Children.Add(_lockGlyph);
        _count = UiFactory.Text(string.Empty, "Orbit.Text.Caption");
        _count.VerticalAlignment = VerticalAlignment.Center;
        _count.Margin = new Thickness(8, 0, 4, 0);
        DockPanel.SetDock(_count, Dock.Right);
        header.Children.Add(_count);
        _title = UiFactory.Text(model.Title, "Orbit.Text.Subtitle");
        _title.TextWrapping = TextWrapping.NoWrap;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        _title.VerticalAlignment = VerticalAlignment.Center;
        _title.FontSize = 13.5;
        header.Children.Add(_title);
        header.MouseLeftButtonDown += Header_Down;
        header.MouseMove += Header_Move;
        header.MouseLeftButtonUp += Header_Up;
        header.MouseRightButtonUp += (_, e) => { OpenMenu(); e.Handled = true; };
        content.Children.Add(header);

        var divider = new Border { Height = 1.5, Margin = new Thickness(14, 0, 14, 0), Opacity = 0.85 };
        if (model.Accent is not null)
        {
            var c = ThemeManager.ToColor(model.Accent);
            divider.Background = new LinearGradientBrush(c, Color.FromArgb(10, c.R, c.G, c.B), 0);
        }
        else
        {
            divider.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.PanelLine" + hue);
        }
        DockPanel.SetDock(divider, Dock.Top);
        content.Children.Add(divider);

        DockPanel.SetDock(_quick, Dock.Top);
        _quick.Visibility = Visibility.Collapsed;
        content.Children.Add(_quick);

        _items.Margin = new Thickness(8, 6, 8, 8);
        _scroll = new ScrollViewer { Content = _items, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
        content.Children.Add(_scroll);
        Children.Add(content);

        // Resize grip (bottom-right).
        var grip = new Border { Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Transparent, Cursor = Cursors.SizeNWSE, Margin = new Thickness(0, 0, 2, 2) };
        var gripGlyph = UiFactory.Glyph("", 9, "Orbit.Brush.TextDisabled");
        gripGlyph.Opacity = 0.0;
        grip.Child = gripGlyph;
        grip.MouseEnter += (_, _) => gripGlyph.Opacity = 1;
        grip.MouseLeave += (_, _) => gripGlyph.Opacity = 0;
        grip.MouseLeftButtonDown += Grip_Down;
        grip.MouseMove += Grip_Move;
        grip.MouseLeftButtonUp += Grip_Up;
        Children.Add(grip);

        Width = model.Width;
        Height = model.Collapsed ? HeaderHeight + 2 : model.Height;
        RefreshItems();
        RefreshLock();
        SizeChanged += (_, _) => UpdateBackdrop();

        // Depth on hover: the panel rises a few pixels and its neon rim lights up (one-shot, no loop).
        RenderTransform = _lift;
        MouseEnter += (_, _) =>
        {
            if (_moving || _resizing) return;
            Motion.Animate(_lift, TranslateTransform.YProperty, null, -3, 180, Motion.Damped);
            _rim.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        };
        MouseLeave += (_, _) =>
        {
            Motion.Animate(_lift, TranslateTransform.YProperty, null, 0, 220, Motion.Damped);
            _rim.ClearValue(EffectProperty);
        };
    }

    // ------------------------------------------------------------------ items

    public void RefreshItems()
    {
        _items.Children.Clear();
        var size = (double)Application.Current.FindResource("Orbit.IconSize");
        var preferGlyph = _host.Config.Dock.IconStyle == "orbit";
        foreach (var item in ItemSorter.Sort(Model.Items, Model.Sort))
        {
            var tile = new ItemTile(new ItemViewModel(item, preferGlyph && item.Glyph is not null), _host, Model.Id, false, size) { MenuFactory = ItemMenu };
            _items.Children.Add(tile);
        }
        _count.Text = Model.Items.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        if (Model.Items.Count == 0)
        {
            var hint = UiFactory.Text(Loc.T("panel.empty"), "Orbit.Text.Caption");
            hint.Margin = new Thickness(10, 10, 10, 0);
            hint.TextAlignment = TextAlignment.Left;
            _items.Children.Add(hint);
        }
    }

    private ContextMenu ItemMenu(ItemTile tile)
    {
        var item = tile.Item.Model;
        var m = new ContextMenu();
        m.Items.Add(UiFactory.Menu(Loc.T("item.open"), () => _host.Launch(item), Glyphs.Play, "Enter"));
        if (item.Kind is ItemKind.Application or ItemKind.File or ItemKind.Shortcut or ItemKind.Folder)
        {
            m.Items.Add(UiFactory.Menu(Loc.T("item.reveal"), () => ShellLauncher.RevealInExplorer(item.Target), Glyphs.Folder));
        }
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("item.rename"), () =>
        {
            var name = OrbitDialog.Prompt(Loc.T("item.rename"), string.Empty, item.DisplayName);
            if (!string.IsNullOrWhiteSpace(name)) { item.DisplayName = name; Changed(); }
        }, Glyphs.Edit));
        m.Items.Add(UiFactory.Menu(Loc.T("item.icon"), () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T("item.iconFilter") + "|*.png;*.ico" };
            if (dlg.ShowDialog() == true) { item.IconPath = dlg.FileName; Changed(); }
        }, Glyphs.Palette));
        if (item.IconPath is not null)
        {
            m.Items.Add(UiFactory.Menu(Loc.T("item.iconReset"), () => { item.IconPath = null; Changed(); }, Glyphs.Undo));
        }
        m.Items.Add(UiFactory.Menu(Loc.T("item.addToDock"), () =>
        {
            _host.Config.Dock.Items.Add(item.Clone());
            _host.NotifyDockChanged();
            _host.Sound.Play(SoundEvents.Confirm);
        }, Glyphs.Pin));
        if (!_host.Config.Favorites.Contains(item.Target))
        {
            m.Items.Add(UiFactory.Menu(Loc.T("item.favorite"), () => { _host.Config.Favorites.Add(item.Target); _host.MarkDirty(); }, ""));
        }
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("item.remove"), () => RemoveItem(item), Glyphs.Delete));
        return m;
    }

    /// <summary>Removes only ORBIT's reference. The original file is never touched. Offers undo.</summary>
    private void RemoveItem(OrbitItem item)
    {
        var index = Model.Items.IndexOf(item);
        if (index < 0) return;
        Model.Items.RemoveAt(index);
        Changed();
        _host.ShowToast(Loc.T("toast.referenceRemoved", item.DisplayName), () =>
        {
            Model.Items.Insert(Math.Min(index, Model.Items.Count), item);
            Changed();
        });
    }

    private void Changed()
    {
        RefreshItems();
        _host.MarkDirty();
        _host.RefreshOrbitEntries();
    }

    // ------------------------------------------------------------------ panel menu

    private void OpenMenu()
    {
        var m = new ContextMenu { PlacementTarget = this };
        m.Items.Add(UiFactory.Menu(Loc.T("panel.addFiles"), AddFiles, Glyphs.Add));
        m.Items.Add(UiFactory.Menu(Loc.T("panel.addFolder"), AddFolder, Glyphs.Folder));
        m.Items.Add(UiFactory.Menu(Loc.T("panel.addLink"), AddLink, Glyphs.Link));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("panel.rename"), Rename, Glyphs.Edit));
        var sort = new MenuItem { Header = Loc.T("panel.sort"), Icon = UiFactory.Glyph(Glyphs.Sort, 13, "Orbit.Brush.TextSecondary") };
        foreach (var mode in Enum.GetValues<SortMode>())
        {
            if (mode == SortMode.RecentUse && !_host.Config.Privacy.RecentHistoryEnabled) continue;
            var mm = mode;
            sort.Items.Add(UiFactory.Menu(Loc.T("sort." + mode), () => { Model.Sort = mm; Changed(); }, null, null, Model.Sort == mode));
        }
        m.Items.Add(sort);
        var color = new MenuItem { Header = Loc.T("panel.color"), Icon = UiFactory.Glyph(Glyphs.Palette, 13, "Orbit.Brush.TextSecondary") };
        foreach (var (key, hex) in new (string, string?)[] { ("color.theme", null), ("color.celeste", "#79C9F2"), ("color.titanium", "#A9B6C3"), ("color.amber", "#E3A447"), ("color.mint", "#6FD3A6"), ("color.coral", "#F07C7C"), ("color.violet", "#A99BF2") })
        {
            var h = hex;
            color.Items.Add(UiFactory.Menu(Loc.T(key), () => { Model.Accent = h; _surface.RebuildPanels(); _host.MarkDirty(); }, null, null, Model.Accent == hex));
        }
        m.Items.Add(color);
        var opacity = new MenuItem { Header = Loc.T("panel.opacity") };
        foreach (var o in new[] { 1.0, 0.9, 0.8, 0.7, 0.6 })
        {
            var oo = o;
            opacity.Items.Add(UiFactory.Menu($"{o * 100:0} %", () => { Model.Opacity = oo; Opacity = oo; _host.MarkDirty(); }, null, null, Math.Abs(Model.Opacity - o) < 0.01));
        }
        m.Items.Add(opacity);
        var bg = new MenuItem { Header = Loc.T("panel.background"), Icon = UiFactory.Glyph(Glyphs.Photo, 13, "Orbit.Brush.TextSecondary") };
        bg.Items.Add(UiFactory.Menu(Loc.T("panel.bgImage"), () => PickBackground(video: false), Glyphs.Photo));
        bg.Items.Add(UiFactory.Menu(Loc.T("panel.bgVideo"), () => PickBackground(video: true), Glyphs.Video));
        if (Model.Background is not null)
        {
            var dim = new MenuItem { Header = Loc.T("panel.bgDim") };
            foreach (var d in new[] { 0.0, 0.25, 0.45, 0.65 })
            {
                var dd = d;
                dim.Items.Add(UiFactory.Menu($"{d * 100:0} %", () => { Model.BackgroundDim = dd; LoadPersonalBackground(); _host.MarkDirty(); }, null, null, Math.Abs(Model.BackgroundDim - d) < 0.01));
            }
            bg.Items.Add(dim);
            bg.Items.Add(UiFactory.Menu(Loc.T("panel.bgRemove"), () => { Model.Background = null; LoadPersonalBackground(); _host.MarkDirty(); }, Glyphs.Delete));
        }
        m.Items.Add(bg);
        var size = new MenuItem { Header = Loc.T("panel.size"), Icon = UiFactory.Glyph(Glyphs.Grid, 13, "Orbit.Brush.TextSecondary") };
        foreach (var (ps, w, h) in new[] { (PanelSize.Compact, 248.0, 176.0), (PanelSize.Medium, 360.0, 240.0), (PanelSize.Large, 520.0, 360.0), (PanelSize.Horizontal, 640.0, 176.0), (PanelSize.Vertical, 224.0, 480.0) })
        {
            var (pw, ph, pss) = (w, h, ps);
            size.Items.Add(UiFactory.Menu(Loc.T("size." + ps), () => { Model.Size = pss; Model.Width = pw; Model.Height = ph; ApplyGeometry(true); _host.MarkDirty(); }, null, null, Model.Size == ps));
        }
        m.Items.Add(size);
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T(Model.Collapsed ? "panel.expand" : "panel.collapse"), ToggleCollapse, Model.Collapsed ? Glyphs.Expand : Glyphs.Collapse));
        m.Items.Add(UiFactory.Menu(Loc.T(Model.Locked ? "panel.unlock" : "panel.lock"), ToggleLock, Model.Locked ? Glyphs.Unlock : Glyphs.Lock));
        m.Items.Add(UiFactory.Menu(Loc.T("panel.duplicate"), () =>
        {
            _host.ActiveSpace.Panels.Add(Model.Duplicate());
            _surface.RebuildPanels();
            _host.MarkDirty();
        }, Glyphs.Copy));
        var move = new MenuItem { Header = Loc.T("panel.moveTo") };
        foreach (var s in _host.Config.Spaces.Where(s => s.Id != _host.ActiveSpace.Id))
        {
            var target = s;
            move.Items.Add(UiFactory.Menu(s.Name, () =>
            {
                _host.ActiveSpace.Panels.Remove(Model);
                target.Panels.Add(Model);
                _surface.RebuildPanels();
                _host.MarkDirty();
                _host.ShowToast(Loc.T("toast.panelMoved", Model.Title, target.Name));
            }, s.Glyph));
        }
        m.Items.Add(move);
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("panel.delete"), () =>
        {
            if (OrbitDialog.Confirm(Loc.T("panel.deleteTitle"), Loc.T("panel.deleteBody", Model.Title, Model.Items.Count), Loc.T("panel.delete"), danger: true))
            {
                _surface.RemovePanel(Model);
            }
        }, Glyphs.Delete));
        m.IsOpen = true;
    }

    private void Rename()
    {
        var name = OrbitDialog.Prompt(Loc.T("panel.rename"), string.Empty, Model.Title);
        if (string.IsNullOrWhiteSpace(name)) return;
        Model.Title = name;
        _title.Text = name;
        _host.MarkDirty();
    }

    private void AddFiles()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Title = Loc.T("panel.addFiles"), DereferenceLinks = false };
        if (dlg.ShowDialog() == true) AddPaths(dlg.FileNames);
    }

    private void AddFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Multiselect = true, Title = Loc.T("panel.addFolder") };
        if (dlg.ShowDialog() == true) AddPaths(dlg.FolderNames);
    }

    private void AddLink()
    {
        var url = OrbitDialog.Prompt(Loc.T("panel.addLink"), Loc.T("panel.addLinkHint"), "https://");
        if (url is null) return;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
        {
            _host.Sound.Play(SoundEvents.Error);
            _host.ShowToast(Loc.T("toast.invalidUrl"));
            return;
        }
        Model.Items.Add(new OrbitItem { Kind = ItemKind.Url, Target = u.AbsoluteUri, DisplayName = u.Host });
        Changed();
    }

    public void AddPaths(IEnumerable<string> paths)
    {
        var added = 0;
        foreach (var p in paths.Take(200))
        {
            if (Model.Items.Any(i => string.Equals(i.Target, p, StringComparison.OrdinalIgnoreCase))) continue;
            Model.Items.Add(ShellLauncher.ItemFromTarget(p));
            added++;
        }
        if (added > 0)
        {
            _host.Sound.Play(SoundEvents.Confirm);
            Changed();
        }
    }

    // ------------------------------------------------------------------ personal background (image or looping video)

    public static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"];
    public static readonly string[] VideoExtensions = [".mp4", ".m4v", ".wmv", ".avi", ".mov", ".webm"];

    private void PickBackground(bool video)
    {
        var exts = video ? VideoExtensions : ImageExtensions;
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = Loc.T(video ? "panel.bgVideoFilter" : "panel.bgImageFilter") + "|" + string.Join(";", exts.Select(e => "*" + e)) };
        if (dlg.ShowDialog() != true) return;
        if (!video && new FileInfo(dlg.FileName).Length > 64L * 1024 * 1024) { _host.ShowToast(Loc.T("toast.fileTooLarge")); return; }
        Model.Background = dlg.FileName;
        LoadPersonalBackground();
        _host.Sound.Play(SoundEvents.Confirm);
        _host.MarkDirty();
    }

    private static bool IsVideo(string path) => VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    private void LoadPersonalBackground()
    {
        StopVideo();
        _media.Children.Clear();
        var path = Model.Background;
        if (string.IsNullOrWhiteSpace(path)) return;
        if (!File.Exists(path))
        {
            Log.Warn("panel background missing: " + path);
            return;
        }
        try
        {
            if (IsVideo(path))
            {
                _video = new MediaElement
                {
                    Source = new Uri(path),
                    LoadedBehavior = MediaState.Manual,
                    UnloadedBehavior = MediaState.Close,
                    IsMuted = true,
                    Volume = 0,
                    Stretch = Stretch.UniformToFill,
                    ScrubbingEnabled = true,
                };
                _video.MediaEnded += (_, _) => { if (_video is not null) { _video.Position = TimeSpan.Zero; _video.Play(); } };
                _video.MediaFailed += (_, e) => { Log.Warn("panel video: " + e.ErrorException?.Message); _host.ShowToast(Loc.T("panel.bgVideoFailed")); };
                _media.Children.Add(_video);
                UpdateVideoState();
                _host.FullscreenChanged += OnFullscreen;
                _host.GhostChanged += OnGhost;
                IsVisibleChanged += OnVisibleChanged;
            }
            else
            {
                var img = new System.Windows.Media.Imaging.BitmapImage();
                img.BeginInit();
                img.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                img.DecodePixelWidth = (int)Math.Clamp(Model.Width * 2, 400, 1600);
                img.UriSource = new Uri(path);
                img.EndInit();
                img.Freeze();
                _media.Children.Add(new Image { Source = img, Stretch = Stretch.UniformToFill });
            }
            var dim = new Border { Background = new SolidColorBrush(Color.FromArgb((byte)(255 * Math.Clamp(Model.BackgroundDim, 0, 0.85)), 0, 0, 0)) };
            _media.Children.Add(dim);
            ClipMedia();
            Motion.FadeIn(_media, 260);
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException or InvalidOperationException or ArgumentException)
        {
            Log.Warn("panel background: " + ex.Message);
            _host.ShowToast(Loc.T("panel.bgFailed"));
            _media.Children.Clear();
        }
    }

    private void ClipMedia()
    {
        var r = (CornerRadius)Application.Current.FindResource("Orbit.Radius");
        _media.Clip = new RectangleGeometry(new Rect(0, 0, _media.ActualWidth, _media.ActualHeight), r.TopLeft, r.TopLeft);
    }

    /// <summary>The loop plays only while it can be seen and effects are allowed; otherwise it holds a still frame.</summary>
    private void UpdateVideoState()
    {
        if (_video is null) return;
        var play = IsVisible && !_host.FullscreenActive && !_host.Ghost && _host.Effects.AnimationsEnabled;
        if (play) _video.Play();
        else _video.Pause();
    }

    private void OnFullscreen(bool _) => Dispatcher.BeginInvoke(UpdateVideoState);
    private void OnGhost(bool _) => UpdateVideoState();
    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e) => UpdateVideoState();

    private void StopVideo()
    {
        if (_video is null) return;
        _host.FullscreenChanged -= OnFullscreen;
        _host.GhostChanged -= OnGhost;
        IsVisibleChanged -= OnVisibleChanged;
        _video.Stop();
        _video.Close();
        _video = null;
    }

    /// <summary>Called when the panel is removed from the desktop so the decoder is released.</summary>
    public void ReleaseMedia() => StopVideo();

    // ------------------------------------------------------------------ quick add (mini search)

    private static readonly HashSet<SearchCategory> QuickCategories =
        [SearchCategory.Application, SearchCategory.Shortcut, SearchCategory.Folder, SearchCategory.Document, SearchCategory.Recent, SearchCategory.SystemTool];

    /// <summary>Opens a small search field inside the panel: type a name, pick a result, and it is added here.</summary>
    private void ToggleQuickAdd()
    {
        if (_quick.Visibility == Visibility.Visible)
        {
            CloseQuickAdd();
            return;
        }
        if (Model.Collapsed) ToggleCollapse();
        _quick.Children.Clear();
        var results = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
        var box = new TextBox { MinHeight = 30, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(box, Loc.T("panel.quickAdd"));
        var hint = UiFactory.Text(Loc.T("panel.quickAddHint"), "Orbit.Text.Caption");
        hint.Margin = new Thickness(10, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.IsHitTestVisible = false;
        var field = new Grid();
        field.Children.Add(box);
        field.Children.Add(hint);
        _quick.Children.Add(field);
        _quick.Children.Add(results);
        _quickBox = box;
        var current = new List<SearchEntry>();

        void Update()
        {
            hint.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            results.Children.Clear();
            current.Clear();
            var q = box.Text.Trim();
            if (q.Length == 0) return;
            current.AddRange(_host.Search.Query(q, 24).Select(r => r.Entry).Where(e => QuickCategories.Contains(e.Category)).Take(5));
            if (current.Count == 0 && (File.Exists(q) || Directory.Exists(q)))
            {
                var it = ShellLauncher.ItemFromTarget(q);
                current.Add(new SearchEntry(it.DisplayName, q, SearchCategory.Document, it.Target, it.Kind));
            }
            if (current.Count == 0)
            {
                var none = UiFactory.Text(Loc.T("panel.quickAddNone"), "Orbit.Text.Caption");
                none.Margin = new Thickness(8, 6, 0, 4);
                results.Children.Add(none);
                return;
            }
            for (var i = 0; i < current.Count; i++)
            {
                var e = current[i];
                var row = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), HorizontalContentAlignment = HorizontalAlignment.Stretch, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 1, 0, 1) };
                var rc = new DockPanel();
                var plus = UiFactory.Glyph(Glyphs.Add, 11, "Orbit.Brush.Accent");
                DockPanel.SetDock(plus, Dock.Right);
                rc.Children.Add(plus);
                var g = UiFactory.Glyph(e.Glyph ?? KindGlyph(e.Kind), 13, i == 0 ? "Orbit.Brush.Accent" : "Orbit.Brush.TextSecondary");
                g.Margin = new Thickness(0, 0, 8, 0);
                rc.Children.Add(g);
                var label = new StackPanel();
                label.Children.Add(new TextBlock { Text = e.Title, TextTrimming = TextTrimming.CharacterEllipsis });
                if (!string.IsNullOrEmpty(e.Subtitle)) label.Children.Add(new TextBlock { Text = e.Subtitle, FontSize = 10.5, Opacity = 0.65, TextTrimming = TextTrimming.CharacterEllipsis });
                rc.Children.Add(label);
                row.Content = rc;
                row.Click += (_, _) => AddEntry(e);
                results.Children.Add(row);
                Motion.SlideIn(row, 0, -6, 160 + i * 30);
            }
        }

        box.TextChanged += (_, _) => Update();
        box.PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && current.Count > 0) { AddEntry(current[0]); e.Handled = true; }
            else if (e.Key == Key.Escape) { CloseQuickAdd(); e.Handled = true; }
        };
        Update();
        _quick.Visibility = Visibility.Visible;
        WallpaperFlyout.DropIn(_quick);
        // The desktop layer is a non-activating tool window: activate it so the field can take keystrokes.
        Window.GetWindow(this)?.Activate();
        Dispatcher.BeginInvoke(() => { box.Focus(); Keyboard.Focus(box); }, System.Windows.Threading.DispatcherPriority.Input);

        void AddEntry(SearchEntry e)
        {
            if (Model.Items.Any(i => string.Equals(i.Target, e.Target, StringComparison.OrdinalIgnoreCase)))
            {
                _host.ShowToast(Loc.T("panel.quickAddExists", e.Title));
                return;
            }
            Model.Items.Add(new OrbitItem { Kind = e.Kind, Target = e.Target, DisplayName = e.Title, Glyph = e.Kind == ItemKind.SystemTool ? e.Glyph : null });
            _host.Sound.Play(SoundEvents.Confirm);
            Changed();
            box.Clear();
            box.Focus();
        }
    }

    private void CloseQuickAdd()
    {
        Motion.FadeOut(_quick, 120, () => _quick.Children.Clear());
        _quickBox = null;
    }

    private static string KindGlyph(ItemKind k) => k switch
    {
        ItemKind.Folder => Glyphs.Folder,
        ItemKind.File => Glyphs.Document,
        ItemKind.Url => Glyphs.Link,
        _ => Glyphs.App,
    };

    // ------------------------------------------------------------------ collapse / lock

    private void ToggleCollapse()
    {
        Model.Collapsed = !Model.Collapsed;
        _collapseButton.Content = Model.Collapsed ? Glyphs.Expand : Glyphs.Collapse;
        _collapseButton.ToolTip = Loc.T(Model.Collapsed ? "panel.expand" : "panel.collapse");
        _host.Sound.Play(Model.Collapsed ? SoundEvents.PanelClose : SoundEvents.PanelOpen);
        var to = Model.Collapsed ? HeaderHeight + 2 : Model.Height;
        Motion.Animate(this, HeightProperty, ActualHeight, to, Model.Collapsed ? 180 : 240, Motion.Pneumatic, () =>
        {
            BeginAnimation(HeightProperty, null);
            Height = to;
        });
        _host.MarkDirty();
    }

    private void ToggleLock()
    {
        Model.Locked = !Model.Locked;
        _host.Sound.Play(Model.Locked ? SoundEvents.Lock : SoundEvents.Unlock);
        RefreshLock();
        _host.MarkDirty();
    }

    public void RefreshLock()
    {
        var locked = Model.Locked || _host.Config.Layout.LayoutLocked;
        _lockGlyph.Visibility = locked ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool IsLocked => Model.Locked || _host.Config.Layout.LayoutLocked;

    // ------------------------------------------------------------------ move / resize with magnetic layout

    private void Header_Down(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ToggleCollapse();
            e.Handled = true;
            return;
        }
        if (IsLocked) return;
        _moving = true;
        _dragStart = e.GetPosition((IInputElement)Parent);
        _panelStart = new Point(Canvas.GetLeft(this), Canvas.GetTop(this));
        ((UIElement)sender).CaptureMouse();
        Panel.SetZIndex(this, 1000);
        e.Handled = true;
    }

    private void Header_Move(object sender, MouseEventArgs e)
    {
        if (!_moving) return;
        var p = e.GetPosition((IInputElement)Parent);
        var raw = new RectD(_panelStart.X + p.X - _dragStart.X, _panelStart.Y + p.Y - _dragStart.Y, ActualWidth, ActualHeight);
        var snap = Snap(raw);
        Canvas.SetLeft(this, snap.Rect.X);
        Canvas.SetTop(this, snap.Rect.Y);
        _surface.ShowGuides(snap.Guides);
        UpdateBackdrop();
    }

    private void Header_Up(object sender, MouseButtonEventArgs e)
    {
        if (!_moving) return;
        _moving = false;
        ((UIElement)sender).ReleaseMouseCapture();
        Panel.SetZIndex(this, 0);
        _surface.HideGuides();
        var r = new RectD(Canvas.GetLeft(this), Canvas.GetTop(this), ActualWidth, ActualHeight);
        if (_host.Config.Layout.PreventOverlap)
        {
            r = MagneticLayout.AvoidOverlap(r, _surface.OtherPanelRects(Model).ToList(), ToRectD(_surface.Bounds), _host.Config.Layout.GridSize);
        }
        Model.X = r.X;
        Model.Y = r.Y;
        ApplyGeometry(false);
        _host.MarkDirty();
    }

    private SnapResult Snap(RectD raw)
    {
        var l = _host.Config.Layout;
        var bounds = ToRectD(_surface.Bounds);
        var snapGrid = l.SnapToGrid && !Keyboard.IsKeyDown(Key.LeftAlt);
        var magnetic = l.Magnetic && !Keyboard.IsKeyDown(Key.LeftAlt);
        return MagneticLayout.Snap(raw, _surface.OtherPanelRects(Model), bounds, l.GridSize, l.MagnetThreshold, l.Margin, snapGrid, magnetic);
    }

    private void Grip_Down(object sender, MouseButtonEventArgs e)
    {
        if (IsLocked || Model.Collapsed) return;
        _resizing = true;
        _dragStart = e.GetPosition((IInputElement)Parent);
        _sizeStart = new Size(ActualWidth, ActualHeight);
        ((UIElement)sender).CaptureMouse();
        e.Handled = true;
    }

    private void Grip_Move(object sender, MouseEventArgs e)
    {
        if (!_resizing) return;
        var p = e.GetPosition((IInputElement)Parent);
        var g = _host.Config.Layout.SnapToGrid ? _host.Config.Layout.GridSize : 1;
        var w = Math.Max(200, Math.Round((_sizeStart.Width + p.X - _dragStart.X) / g) * g);
        var h = Math.Max(120, Math.Round((_sizeStart.Height + p.Y - _dragStart.Y) / g) * g);
        var b = _surface.Bounds;
        Width = Math.Min(w, b.Right - Canvas.GetLeft(this));
        Height = Math.Min(h, b.Bottom - Canvas.GetTop(this));
    }

    private void Grip_Up(object sender, MouseButtonEventArgs e)
    {
        if (!_resizing) return;
        _resizing = false;
        ((UIElement)sender).ReleaseMouseCapture();
        Model.Width = Width;
        Model.Height = Height;
        Model.Size = PanelSize.Custom;
        _host.MarkDirty();
    }

    /// <summary>Positions the panel from its model, clamped to the visible work area (the stored position is kept, so a reconnected monitor restores it).</summary>
    public void ApplyGeometry(bool animate)
    {
        var bounds = ToRectD(_surface.Bounds);
        var r = MagneticLayout.Clamp(new RectD(Model.X, Model.Y, Model.Width, Model.Collapsed ? HeaderHeight + 2 : Model.Height), bounds);
        Canvas.SetLeft(this, r.X);
        Canvas.SetTop(this, r.Y);
        if (animate)
        {
            Motion.Animate(this, WidthProperty, ActualWidth > 0 ? ActualWidth : r.Width, r.Width, 200, Motion.Damped, () => { BeginAnimation(WidthProperty, null); Width = r.Width; });
            Motion.Animate(this, HeightProperty, ActualHeight > 0 ? ActualHeight : r.Height, r.Height, 200, Motion.Damped, () => { BeginAnimation(HeightProperty, null); Height = r.Height; });
        }
        else
        {
            Width = r.Width;
            Height = r.Height;
        }
        UpdateBackdrop();
    }

    public void UpdateBackdrop()
    {
        var img = _host.Effects.UseBlurredBackdrop ? _surface.BackdropImage : null;
        _backdrop.Visibility = img is null ? Visibility.Collapsed : Visibility.Visible;
        if (img is null) return;
        if (!ReferenceEquals(_backdropBrush.ImageSource, img)) _backdropBrush.ImageSource = img;
        var s = _surface.SurfaceSize;
        if (s.Width <= 0 || s.Height <= 0) return;
        var x = Canvas.GetLeft(this);
        var y = Canvas.GetTop(this);
        if (double.IsNaN(x) || double.IsNaN(y)) return;
        _backdropBrush.Viewbox = new Rect(x / s.Width, y / s.Height, Math.Max(1, ActualWidth) / s.Width, Math.Max(1, ActualHeight) / s.Height);
    }

    private static RectD ToRectD(Rect r) => new(r.X, r.Y, r.Width, r.Height);

    // ------------------------------------------------------------------ drag & drop

    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(ItemTile.DragFormat) ? DragDropEffects.Move
                  : e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Link
                  : DragDropEffects.None;
        e.Handled = true;
        base.OnDragOver(e);
    }

    protected override void OnDrop(DragEventArgs e)
    {
        if (e.Data.GetData(ItemTile.DragFormat) is ItemDragPayload payload)
        {
            var index = DropIndex(e.GetPosition(_items));
            if (_surface.MoveItem(payload, Model, index)) _host.Sound.Play(SoundEvents.Confirm);
        }
        else if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            // Explorer drops become references (DragDropEffects.Link): files are never moved or copied.
            AddPaths(files);
        }
        e.Handled = true;
        base.OnDrop(e);
    }

    private int DropIndex(Point p)
    {
        var i = 0;
        foreach (UIElement child in _items.Children)
        {
            if (child is ItemTile t)
            {
                var pos = t.TranslatePoint(new Point(t.ActualWidth / 2, t.ActualHeight / 2), _items);
                if (p.Y < pos.Y - t.ActualHeight / 2 || (p.Y < pos.Y + t.ActualHeight / 2 && p.X < pos.X)) return i;
                i++;
            }
        }
        return i;
    }
}
