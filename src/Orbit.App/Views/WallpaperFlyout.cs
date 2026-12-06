using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.UI;

namespace Orbit.App.Views;

/// <summary>
/// Drop-down wallpaper picker anchored to the spaces bar: thumbnails of every built-in wallpaper,
/// previous/next stepping, a custom image and "follow the theme". Applies to the active space.
/// </summary>
public static class WallpaperFlyout
{
    private static Popup? _open;

    public static void Show(OrbitHost host, FrameworkElement anchor, Action<OrbitSpace> pickFile, Action<OrbitSpace> pickVideo)
    {
        if (_open is { IsOpen: true }) { _open.IsOpen = false; return; }
        var space = host.ActiveSpace;
        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.None,
            HorizontalOffset = -420,
            VerticalOffset = 8,
        };

        var root = new StackPanel { Width = 520 };
        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
        var title = UiFactory.Text(Loc.T("wall.title"), "Orbit.Text.Subtitle");
        title.VerticalAlignment = VerticalAlignment.Center;
        var nav = new StackPanel { Orientation = Orientation.Horizontal };
        nav.Children.Add(UiFactory.IconButton(Glyphs.Back, Loc.T("wall.prev"), () => host.CycleWallpaper(-1), 30));
        nav.Children.Add(UiFactory.IconButton(Glyphs.Forward, Loc.T("wall.next"), () => host.CycleWallpaper(1), 30));
        DockPanel.SetDock(nav, Dock.Right);
        header.Children.Add(nav);
        header.Children.Add(title);
        root.Children.Add(header);

        var grid = new UniformGrid { Columns = 3 };
        var current = Path.GetFileName(host.WallpaperPath(space));
        var tiles = new List<(Border Frame, string File)>();
        foreach (var file in host.BuiltInWallpapers())
        {
            var f = file;
            var thumb = Path.Combine(OrbitHost.WallpaperDir, "thumb-" + Path.GetFileNameWithoutExtension(file) + ".jpg");
            var img = new Image { Stretch = Stretch.UniformToFill, Height = 88 };
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 320;
                bmp.UriSource = new Uri(File.Exists(thumb) ? thumb : Path.Combine(OrbitHost.WallpaperDir, file));
                bmp.EndInit();
                bmp.Freeze();
                img.Source = bmp;
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or UriFormatException) { }

            var frame = new Border
            {
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(2),
                Margin = new Thickness(4),
                Cursor = Cursors.Hand,
                ClipToBounds = true,
                Child = new Border { CornerRadius = new CornerRadius(6), Child = img, ClipToBounds = true },
                ToolTip = Pretty(file),
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = new ScaleTransform(1, 1),
            };
            frame.SetResourceReference(Border.BorderBrushProperty, "Orbit.Brush.Border");
            frame.MouseEnter += (_, _) => { Motion.Animate(frame.RenderTransform, ScaleTransform.ScaleXProperty, null, 1.05, 140, Motion.Damped); Motion.Animate(frame.RenderTransform, ScaleTransform.ScaleYProperty, null, 1.05, 140, Motion.Damped); host.Sound.Play(SoundEvents.Hover); };
            frame.MouseLeave += (_, _) => { Motion.Animate(frame.RenderTransform, ScaleTransform.ScaleXProperty, null, 1, 160, Motion.Damped); Motion.Animate(frame.RenderTransform, ScaleTransform.ScaleYProperty, null, 1, 160, Motion.Damped); };
            frame.MouseLeftButtonUp += (_, _) => { host.SetWallpaper(space, "wp:" + f); host.Sound.Play(SoundEvents.Confirm); Mark(f); };
            tiles.Add((frame, f));
            grid.Children.Add(frame);
        }
        root.Children.Add(new ScrollViewer { Content = grid, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var foot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        foot.Children.Add(UiFactory.Button(Loc.T("wall.fromFile"), () => { popup.IsOpen = false; pickFile(space); }, "", Glyphs.Folder));
        var video = UiFactory.Button(Loc.T("wall.video"), () => { popup.IsOpen = false; pickVideo(space); }, "", Glyphs.Video);
        video.Margin = new Thickness(8, 0, 0, 0);
        foot.Children.Add(video);
        var reset = UiFactory.Button(Loc.T("wall.themeDefault"), () => { host.SetWallpaper(space, null); Mark(Path.GetFileName(host.WallpaperPath(space))); }, "Orbit.Button.Ghost", Glyphs.Undo);
        reset.Margin = new Thickness(8, 0, 0, 0);
        foot.Children.Add(reset);
        root.Children.Add(foot);

        Mark(current);
        var card = UiFactory.Card(root, new Thickness(16, 14, 16, 14));
        card.Margin = new Thickness(14);
        popup.Child = card;
        popup.Closed += (_, _) => { host.WallpaperChanged -= Sync; if (ReferenceEquals(_open, popup)) _open = null; };
        host.WallpaperChanged += Sync;
        _open = popup;
        popup.IsOpen = true;
        DropIn(card);

        void Sync() => Mark(Path.GetFileName(host.WallpaperPath(space)));

        void Mark(string selected)
        {
            foreach (var (frame, file) in tiles)
            {
                var on = string.Equals(file, selected, StringComparison.OrdinalIgnoreCase);
                frame.SetResourceReference(Border.BorderBrushProperty, on ? "Orbit.Brush.NeonGradient" : "Orbit.Brush.Border");
                if (on) frame.SetResourceReference(UIElement.EffectProperty, "Orbit.Effect.NeonGlow");
                else frame.ClearValue(UIElement.EffectProperty);
            }
        }
    }

    /// <summary>Unfolds a drop-down from its top edge: scale Y from 0.92 plus a short slide and fade.</summary>
    public static void DropIn(FrameworkElement e)
    {
        e.RenderTransformOrigin = new Point(0.5, 0);
        var st = new ScaleTransform(1, 0.92);
        e.RenderTransform = st;
        Motion.Animate(st, ScaleTransform.ScaleYProperty, 0.92, 1, 240, Motion.Pneumatic);
        Motion.FadeIn(e, 180);
    }

    private static string Pretty(string file)
    {
        var n = Path.GetFileNameWithoutExtension(file).Replace("neon-", string.Empty, StringComparison.Ordinal).Replace('-', ' ');
        return string.Concat(n[..1].ToUpperInvariant(), n.AsSpan(1));
    }
}
