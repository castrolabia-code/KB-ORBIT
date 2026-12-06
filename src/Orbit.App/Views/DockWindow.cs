using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Orbit.App.Services;
using Orbit.App.ViewModels;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>
/// ORBIT Dock: a floating launcher that coexists with the Windows taskbar. It never reserves
/// screen space, never covers the taskbar's own area (it lives inside the work area), steps
/// aside for full-screen apps, and can auto-hide.
/// </summary>
public sealed class DockWindow : Window
{
    private readonly OrbitHost _host;
    private readonly ContentControl _card;
    private readonly StackPanel _items = new();
    private readonly Grid _shell = new();
    private readonly DispatcherTimer _hideTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private bool _hidden;
    private bool _suppressed;

    public DockWindow(OrbitHost host)
    {
        _host = host;
        Title = "KB - ORBIT Dock";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        UseLayoutRounding = true;
        AllowDrop = true;
        AutomationProperties.SetName(this, "ORBIT Dock");

        _card = new ContentControl { Style = UiFactory.S("Orbit.Card"), Content = _items, Padding = new Thickness(8), Margin = new Thickness(18) };
        _shell.Children.Add(_card);
        Content = _shell;
        Rebuild();

        host.DockChanged += Rebuild;
        host.AppearanceChanged += Rebuild;
        host.ConfigReplaced += Rebuild;
        host.GhostChanged += _ => ApplyVisibility();
        SizeChanged += (_, _) => Reposition();
        MouseEnter += (_, _) => { _hideTimer.Stop(); if (_hidden) Reveal(); };
        MouseLeave += (_, _) => { if (_host.Config.Dock.AutoHide) _hideTimer.Start(); };
        _hideTimer.Tick += (_, _) => { _hideTimer.Stop(); Retract(); };
        SourceInitialized += (_, _) =>
        {
            WindowBehaviors.MakeToolWindow(this);
            WindowBehaviors.MakeNoActivate(this);
        };
        Loaded += (_, _) =>
        {
            Reposition();
            Motion.SlideIn(_card, 0, Offset().Y * 0.4, 320);
            if (_host.Config.Dock.AutoHide) _hideTimer.Start();
        };
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(ItemTile.DragFormat) ? DragDropEffects.Link : DragDropEffects.None; e.Handled = true; };
        Drop += OnDrop;
    }

    private bool Vertical => _host.Config.Dock.Position is Edge.Left or Edge.Right;

    public void Rebuild()
    {
        var d = _host.Config.Dock;
        _items.Children.Clear();
        _items.Orientation = Vertical ? Orientation.Vertical : Orientation.Horizontal;
        _shell.Opacity = d.Opacity;
        var items = new List<OrbitItem>(d.Items);
        var space = _host.Config.ActiveSpace;
        if (space is { UseGlobalDock: false }) items = space.DockItems;
        var preferGlyph = d.IconStyle == "orbit";
        foreach (var item in items)
        {
            var tile = new ItemTile(new ItemViewModel(item, preferGlyph && item.Glyph is not null || d.IconStyle == "orbit"), _host, "dock", true, d.IconSize) { MenuFactory = ItemMenu };
            _items.Children.Add(tile);
        }
        foreach (var g in _host.Config.LaunchGroups.Take(4))
        {
            var group = g;
            var gi = new OrbitItem { Kind = ItemKind.LaunchGroup, Target = g.Id, DisplayName = "ORBIT Launch · " + g.Name, Glyph = Glyphs.Rocket };
            _items.Children.Add(new ItemTile(new ItemViewModel(gi, true), _host, "dock-group", true, d.IconSize));
        }

        var sep = new Border { Margin = Vertical ? new Thickness(8, 6, 8, 6) : new Thickness(6, 8, 6, 8), Opacity = 0.8 };
        if (Vertical) sep.Height = 1; else sep.Width = 1;
        sep.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Border");
        _items.Children.Add(sep);

        var size = Math.Max(36, d.IconSize * 0.9);
        _items.Children.Add(DockAction(Glyphs.Search, "ORBIT Command", () => App.Instance.OpenCommand(), size));
        _items.Children.Add(DockAction(Glyphs.Ghost, Loc.T("bar.ghost"), () => _host.ToggleGhost(), size));
        _items.Children.Add(DockAction(Glyphs.Settings, "ORBIT Studio", () => App.Instance.OpenStudio(), size));
        ApplyVisibility();
        Dispatcher.BeginInvoke(Reposition, DispatcherPriority.Loaded);
    }

    private Button DockAction(string glyph, string tip, Action a, double size)
    {
        var b = UiFactory.IconButton(glyph, tip, a, size + 12);
        b.FontSize = 17;
        b.MouseEnter += (_, _) => _host.Sound.Play(SoundEvents.Hover);
        return b;
    }

    private ContextMenu ItemMenu(ItemTile tile)
    {
        var item = tile.Item.Model;
        var list = _host.Config.ActiveSpace is { UseGlobalDock: false } s ? s.DockItems : _host.Config.Dock.Items;
        var m = new ContextMenu();
        m.Items.Add(UiFactory.Menu(Loc.T("item.open"), () => _host.Launch(item), Glyphs.Play));
        m.Items.Add(UiFactory.Menu(Loc.T("dock.moveLeft"), () => Move(list, item, -1), Glyphs.Back));
        m.Items.Add(UiFactory.Menu(Loc.T("dock.moveRight"), () => Move(list, item, 1), Glyphs.Forward));
        m.Items.Add(UiFactory.Menu(Loc.T("item.rename"), () =>
        {
            var n = OrbitDialog.Prompt(Loc.T("item.rename"), string.Empty, item.DisplayName);
            if (!string.IsNullOrWhiteSpace(n)) { item.DisplayName = n; _host.NotifyDockChanged(); }
        }, Glyphs.Edit));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("dock.remove"), () =>
        {
            var idx = list.IndexOf(item);
            list.Remove(item);
            _host.NotifyDockChanged();
            _host.ShowToast(Loc.T("toast.referenceRemoved", item.DisplayName), () => { list.Insert(Math.Min(idx, list.Count), item); _host.NotifyDockChanged(); });
        }, Glyphs.Delete));
        m.Items.Add(new Separator());
        m.Items.Add(UiFactory.Menu(Loc.T("dock.settings"), () => App.Instance.OpenStudio("dock"), Glyphs.Settings));
        return m;
    }

    private void Move(List<OrbitItem> list, OrbitItem item, int delta)
    {
        var i = list.IndexOf(item);
        var j = Math.Clamp(i + delta, 0, list.Count - 1);
        if (i < 0 || i == j) return;
        list.RemoveAt(i);
        list.Insert(j, item);
        _host.NotifyDockChanged();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        var list = _host.Config.ActiveSpace is { UseGlobalDock: false } s ? s.DockItems : _host.Config.Dock.Items;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (var f in files.Take(30)) list.Add(ShellLauncher.ItemFromTarget(f));
        }
        else if (e.Data.GetData(ItemTile.DragFormat) is ItemDragPayload p && p.SourceId != "dock")
        {
            var item = _host.Config.Spaces.SelectMany(x => x.Panels).SelectMany(x => x.Items).FirstOrDefault(i => i.Id == p.ItemId);
            if (item is not null) list.Add(item.Clone()); // the dock gets its own reference; the panel keeps its one
        }
        _host.Sound.Play(SoundEvents.Confirm);
        _host.NotifyDockChanged();
    }

    // ------------------------------------------------------------------ placement

    private Rect WorkArea()
    {
        var primary = MonitorService.GetMonitors().FirstOrDefault(m => m.IsPrimary);
        if (primary is null) return SystemParameters.WorkArea;
        var src = PresentationSource.FromVisual(this);
        var scale = src?.CompositionTarget?.TransformToDevice.M11 ?? primary.DpiScale;
        var r = primary.WorkAreaPx;
        return new Rect(r.X / scale, r.Y / scale, r.Width / scale, r.Height / scale);
    }

    private void Reposition()
    {
        if (!IsLoaded && !IsVisible) return;
        var wa = WorkArea();
        var d = _host.Config.Dock;
        double w = ActualWidth, h = ActualHeight;
        double Align(double start, double length, double size) => d.Alignment switch
        {
            DockAlignment.Start => start + 24,
            DockAlignment.End => start + length - size - 24,
            _ => start + (length - size) / 2,
        };
        (Left, Top) = d.Position switch
        {
            Edge.Top => (Align(wa.Left, wa.Width, w), wa.Top + (_host.Config.Appearance.TabPlacement == TabPlacement.Top ? 60 : 0)),
            Edge.Left => (wa.Left, Align(wa.Top, wa.Height, h)),
            Edge.Right => (wa.Right - w, Align(wa.Top, wa.Height, h)),
            _ => (Align(wa.Left, wa.Width, w), wa.Bottom - h),
        };
    }

    private Point Offset()
    {
        var d = 70.0;
        return _host.Config.Dock.Position switch
        {
            Edge.Top => new Point(0, -d),
            Edge.Left => new Point(-d, 0),
            Edge.Right => new Point(d, 0),
            _ => new Point(0, d),
        };
    }

    private void Retract()
    {
        if (_hidden || IsMouseOver) return;
        _hidden = true;
        var o = Offset();
        // Leaves an almost invisible but still hit-testable dock in place so hovering the edge reveals it.
        Motion.SlideOut(_card, o.X, o.Y, 200, () =>
        {
            _card.BeginAnimation(OpacityProperty, null);
            _card.Visibility = Visibility.Visible;
            _card.Opacity = 0.02;
        });
    }

    private void Reveal()
    {
        _hidden = false;
        var o = Offset();
        _card.BeginAnimation(OpacityProperty, null);
        Motion.SlideIn(_card, o.X * 0.6, o.Y * 0.6, 220);
    }

    private bool _minimized;

    /// <summary>Hidden while ORBIT is minimized to the notification area.</summary>
    public void SetMinimized(bool minimized)
    {
        _minimized = minimized;
        ApplyVisibility();
    }

    public void SetSuppressed(bool fullscreen)
    {
        _suppressed = fullscreen;
        ApplyVisibility();
    }

    private void ApplyVisibility()
    {
        var hide = !_host.Config.Dock.Enabled || _suppressed || _minimized || (_host.Ghost && _host.Config.Ghost.HideDock);
        if (hide && IsVisible) Hide();
        else if (!hide && !IsVisible && IsLoaded) Show();
    }

    protected override void OnClosed(EventArgs e)
    {
        _host.DockChanged -= Rebuild;
        _host.AppearanceChanged -= Rebuild;
        _host.ConfigReplaced -= Rebuild;
        _hideTimer.Stop();
        base.OnClosed(e);
    }

    public FrameworkElement DetachRoot()
    {
        Content = null;
        return _shell;
    }
}
