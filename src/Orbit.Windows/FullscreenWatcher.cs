using System.Windows.Interop;

namespace Orbit.Windows;

/// <summary>
/// Learns when a full-screen application (game, video, presentation) takes over, using the
/// documented app-bar notification ABN_FULLSCREENAPP. ORBIT registers as an app bar only to
/// receive this notification: it never reserves screen space (no ABM_SETPOS).
/// </summary>
public sealed class FullscreenWatcher : IDisposable
{
    private readonly HwndSource _source;
    private readonly uint _callback;
    private Native.APPBARDATA _abd;

    public event Action<bool>? FullscreenChanged;
    public bool IsFullscreen { get; private set; }

    public FullscreenWatcher()
    {
        _callback = Native.RegisterWindowMessage("KB-ORBIT-AppBar");
        _source = new HwndSource(new HwndSourceParameters("KB-ORBIT-Fullscreen") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(WndProc);
        _abd = new Native.APPBARDATA
        {
            cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.APPBARDATA>(),
            hWnd = _source.Handle,
            uCallbackMessage = _callback,
        };
        Native.SHAppBarMessage(Native.ABM_NEW, ref _abd);
    }

    /// <summary>Point-in-time check (used at start-up) via SHQueryUserNotificationState.</summary>
    public static bool QueryNow()
    {
        if (Native.SHQueryUserNotificationState(out var state) != 0)
        {
            return false;
        }
        // 2 = QUNS_BUSY (full-screen app), 3 = QUNS_RUNNING_D3D_FULL_SCREEN, 4 = QUNS_PRESENTATION_MODE
        return state is 2 or 3 or 4;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == (int)_callback && wParam.ToInt32() == Native.ABN_FULLSCREENAPP)
        {
            IsFullscreen = lParam != IntPtr.Zero;
            FullscreenChanged?.Invoke(IsFullscreen);
            handled = true;
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        Native.SHAppBarMessage(Native.ABM_REMOVE, ref _abd);
        _source.Dispose();
    }
}
