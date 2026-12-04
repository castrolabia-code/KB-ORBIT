using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Orbit.Windows;

/// <summary>
/// Window integration helpers. The desktop layer is an ordinary top-level window that
/// (1) is hidden from Alt+Tab and the taskbar (WS_EX_TOOLWINDOW),
/// (2) always asks to stay at the bottom of the Z-order, and
/// (3) refuses to be minimised, so it behaves like part of the desktop.
/// Explorer is never modified, injected into or re-parented.
/// </summary>
public static class WindowBehaviors
{
    public static void MakeToolWindow(Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        var ex = Native.GetWindowLong(h, Native.GWL_EXSTYLE);
        ex = (ex | Native.WS_EX_TOOLWINDOW) & ~Native.WS_EX_APPWINDOW;
        Native.SetWindowLong(h, Native.GWL_EXSTYLE, ex);
    }

    public static void MakeNoActivate(Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        Native.SetWindowLong(h, Native.GWL_EXSTYLE, Native.GetWindowLong(h, Native.GWL_EXSTYLE) | Native.WS_EX_NOACTIVATE);
    }

    public static void PinToBottom(Window w)
    {
        var h = new WindowInteropHelper(w).EnsureHandle();
        HwndSource.FromHwnd(h)!.AddHook(BottomHook);
        Native.SetWindowPos(h, Native.HWND_BOTTOM, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    private static IntPtr BottomHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_WINDOWPOSCHANGING)
        {
            var pos = Marshal.PtrToStructure<Native.WINDOWPOS>(lParam);
            pos.hwndInsertAfter = Native.HWND_BOTTOM;
            pos.flags &= ~Native.SWP_NOZORDER;
            Marshal.StructureToPtr(pos, lParam, false);
        }
        else if (msg == Native.WM_SYSCOMMAND && (wParam.ToInt32() & 0xFFF0) == Native.SC_MINIMIZE)
        {
            handled = true;
        }
        return IntPtr.Zero;
    }

    public static void BringToFront(Window w)
    {
        var h = new WindowInteropHelper(w).Handle;
        if (h != IntPtr.Zero)
        {
            Native.SetForegroundWindow(h);
        }
        w.Activate();
    }

    public static void BringToFront(IntPtr handle)
    {
        if (handle != IntPtr.Zero) Native.SetForegroundWindow(handle);
    }
}
