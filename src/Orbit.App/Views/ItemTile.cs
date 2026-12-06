using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Orbit.App.Services;
using Orbit.App.ViewModels;
using Orbit.Audio;
using Orbit.Core.Localization;

namespace Orbit.App.Views;

/// <summary>Drag payload used inside ORBIT only. It never carries a FileDrop, so Explorer can never move real files.</summary>
public sealed record ItemDragPayload(string ItemId, string SourceId);

/// <summary>Launchable tile used by panels (icon + label) and by the dock (icon only).</summary>
public sealed class ItemTile : Border
{
    public const string DragFormat = "KB-ORBIT/item";
    private readonly OrbitHost _host;
    private Point _down;
    private bool _pressed;
    private readonly ScaleTransform _scale = new(1, 1);

    public ItemViewModel Item { get; }
    public string SourceId { get; }
    public Func<ItemTile, ContextMenu>? MenuFactory { get; set; }

    public ItemTile(ItemViewModel item, OrbitHost host, string sourceId, bool dockMode, double iconSize)
    {
        Item = item;
        _host = host;
        SourceId = sourceId;
        Focusable = true;
        FocusVisualStyle = UiFactory.S("Orbit.FocusVisual");
        Cursor = Cursors.Hand;
        Background = Brushes.Transparent;
        SetResourceReference(CornerRadiusProperty, "Orbit.Radius.Small");
        RenderTransform = _scale;
        RenderTransformOrigin = new Point(0.5, 0.5);
        ToolTip = item.IsMissing ? item.Tooltip + "\n" + Loc.T("item.missing") : item.Tooltip;
        AutomationProperties.SetName(this, item.Name);
        KeyboardNavigation.SetIsTabStop(this, true);

        var iconHost = new Grid { Width = iconSize, Height = iconSize, HorizontalAlignment = HorizontalAlignment.Center };
        if (item.UsesImage)
        {
            var img = new Image { Source = item.Icon, Width = iconSize, Height = iconSize, SnapsToDevicePixels = true };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            iconHost.Children.Add(img);
        }
        else
        {
            var plate = new Border { BorderThickness = new Thickness(1) };
            plate.SetResourceReference(BackgroundProperty, "Orbit.Brush.SurfaceRaisedMaterial");
            plate.SetResourceReference(BorderBrushProperty, "Orbit.Brush.NeonRim");
            plate.SetResourceReference(CornerRadiusProperty, "Orbit.Radius.Small");
            plate.Child = UiFactory.Glyph(item.Glyph, iconSize * 0.46, "Orbit.Brush.Accent");
            iconHost.Children.Add(plate);
        }
        if (item.IsMissing)
        {
            var badge = new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, -4, -4) };
            badge.SetResourceReference(BackgroundProperty, "Orbit.Brush.Warning");
            badge.Child = UiFactory.Glyph("", 9, "Orbit.Brush.AccentText");
            iconHost.Children.Add(badge);
            iconHost.Opacity = 0.75;
        }

        if (dockMode)
        {
            Padding = new Thickness(6);
            Child = iconHost;
        }
        else
        {
            SetResourceReference(WidthProperty, "Orbit.TileWidth");
            SetResourceReference(MarginProperty, "Orbit.IconSpacing");
            Padding = new Thickness(4, 8, 4, 6);
            var label = new TextBlock
            {
                Text = item.Name,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 7, 0, 0),
                MaxHeight = 34,
                LineHeight = 16,
                LineStackingStrategy = LineStackingStrategy.BlockLineHeight,
            };
            label.Style = UiFactory.S("Orbit.Text");
            label.FontSize = 12;
            var sp = new StackPanel();
            sp.Children.Add(iconHost);
            sp.Children.Add(label);
            Child = sp;
        }
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        SetResourceReference(BackgroundProperty, "Orbit.Brush.Hover");
        _host.Sound.Play(SoundEvents.Hover);
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleXProperty, null, 1.06, 140, Orbit.UI.Motion.Damped);
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleYProperty, null, 1.06, 140, Orbit.UI.Motion.Damped);
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        Background = Brushes.Transparent;
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleXProperty, null, 1, 180, Orbit.UI.Motion.Damped);
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleYProperty, null, 1, 180, Orbit.UI.Motion.Damped);
        _pressed = false;
        Press(false);
        base.OnMouseLeave(e);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _down = e.GetPosition(this);
        _pressed = true;
        Press(true);
        Focus();
        e.Handled = true;
        base.OnMouseLeftButtonDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_pressed && e.LeftButton == MouseButtonState.Pressed && !_host.Config.Layout.LayoutLocked)
        {
            var p = e.GetPosition(this);
            if (Math.Abs(p.X - _down.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(p.Y - _down.Y) > SystemParameters.MinimumVerticalDragDistance)
            {
                _pressed = false;
                Press(false);
                var data = new DataObject(DragFormat, new ItemDragPayload(Item.Model.Id, SourceId));
                Opacity = 0.5;
                DragDrop.DoDragDrop(this, data, DragDropEffects.Move);
                Opacity = 1;
            }
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_pressed)
        {
            _pressed = false;
            Press(false);
            _host.Launch(Item.Model);
        }
        base.OnMouseLeftButtonUp(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Space)
        {
            _host.Launch(Item.Model);
            e.Handled = true;
        }
        else if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift))
        {
            OpenMenu();
            e.Handled = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        OpenMenu();
        e.Handled = true;
        base.OnMouseRightButtonUp(e);
    }

    private void OpenMenu()
    {
        if (MenuFactory is null) return;
        var menu = MenuFactory(this);
        menu.PlacementTarget = this;
        menu.IsOpen = true;
    }

    private void Press(bool down)
    {
        var to = down ? 0.95 : 1.0;
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleXProperty, null, to, 90, Orbit.UI.Motion.Damped);
        Orbit.UI.Motion.Animate(_scale, ScaleTransform.ScaleYProperty, null, to, 90, Orbit.UI.Motion.Damped);
    }
}
