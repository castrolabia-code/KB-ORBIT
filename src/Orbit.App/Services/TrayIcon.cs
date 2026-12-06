using System.Windows;
using System.Windows.Controls;
using Orbit.Core.Localization;
using Orbit.UI;
using Orbit.App.Views;
using Forms = System.Windows.Forms;

namespace Orbit.App.Services;

/// <summary>Notification-area icon. Always present: it is one of the guaranteed exits from Ghost Mode and safe mode.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly OrbitHost _host;

    public TrayIcon(OrbitHost host)
    {
        _host = host;
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-tray.ico"))?.Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = stream is null ? System.Drawing.SystemIcons.Application : new System.Drawing.Icon(stream),
            Text = "KB - ORBIT " + AppInfo.Version + (host.SafeMode ? " (safe mode)" : string.Empty),
            Visible = true,
        };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Right) ShowMenu();
        };
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                if (App.Instance.Minimized) App.Instance.RestoreOrbit();
                else if (_host.Ghost) _host.SetGhost(false);
                else App.Instance.OpenCommand();
            }
        };
    }

    private void ShowMenu()
    {
        var m = new ContextMenu();
        m.Items.Add(UiFactory.Menu("ORBIT Command", () => App.Instance.OpenCommand(), Glyphs.Search, _host.Config.Hotkeys.Command));
        m.Items.Add(UiFactory.Menu("ORBIT Studio", () => App.Instance.OpenStudio(), Glyphs.Settings, _host.Config.Hotkeys.Studio));
        var music = new MenuItem { Header = "ORBIT Music", Icon = UiFactory.Glyph(Glyphs.Music, 13, "Orbit.Brush.TextSecondary") };
        music.Items.Add(UiFactory.Menu(Loc.T("music.show"), App.Instance.OpenMusic, Glyphs.Music));
        if (App.Instance.MusicActive)
        {
            var playing = App.Instance.Music.IsPlaying;
            music.Items.Add(UiFactory.Menu(Loc.T(playing ? "music.pause" : "music.play"), App.Instance.Music.TogglePlay, playing ? Glyphs.Pause : Glyphs.Play));
            music.Items.Add(UiFactory.Menu(Loc.T("music.next"), App.Instance.Music.Next, Glyphs.Next));
            music.Items.Add(UiFactory.Menu(Loc.T("music.prev"), App.Instance.Music.Previous, Glyphs.Previous));
        }
        m.Items.Add(music);
        m.Items.Add(App.Instance.Minimized
            ? UiFactory.Menu(Loc.T("tray.restore"), App.Instance.RestoreOrbit, Glyphs.Window)
            : UiFactory.Menu(Loc.T("bar.minimize"), App.Instance.MinimizeOrbit, Glyphs.Minimize));
        m.Items.Add(UiFactory.Menu(Loc.T(_host.Ghost ? "ghost.restore" : "menu.ghost"), _host.ToggleGhost, Glyphs.Ghost, _host.Config.Hotkeys.Ghost));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.capsule"), () => App.Instance.QuickCapsule(), Glyphs.Save));
        m.Items.Add(UiFactory.Menu(Loc.T(_host.Config.Sound.Enabled ? "menu.mute" : "menu.unmute"), App.Instance.ToggleMute, _host.Config.Sound.Enabled ? Glyphs.Mute : Glyphs.Volume));
        m.Items.Add(new Separator());
        if (_host.SafeMode) m.Items.Add(UiFactory.Menu(Loc.T("tray.normalRestart"), () => App.Instance.Restart(null), Glyphs.Power));
        else m.Items.Add(UiFactory.Menu(Loc.T("general.safeRestart"), () => App.Instance.Restart("--safe-mode"), Glyphs.Shield));
        m.Items.Add(UiFactory.Menu(Loc.T("menu.exit"), App.Instance.ExitOrbit, Glyphs.Power, _host.Config.Hotkeys.EmergencyExit));
        m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
        m.IsOpen = true;
        // A context menu needs a foreground window to close correctly when clicking elsewhere.
        if (PresentationSource.FromVisual(m) is System.Windows.Interop.HwndSource src) Orbit.Windows.WindowBehaviors.BringToFront(src.Handle);
    }

    public void Notify(string title, string text)
    {
        _icon.BalloonTipTitle = title;
        _icon.BalloonTipText = text;
        _icon.ShowBalloonTip(3000);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
