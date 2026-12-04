using System.Windows;

namespace Orbit.Windows;

public sealed record MonitorInfo(string DeviceName, Rect BoundsPx, Rect WorkAreaPx, double DpiScale, bool IsPrimary)
{
    /// <summary>Work area in WPF device-independent units for this monitor.</summary>
    public Rect WorkAreaDip => new(WorkAreaPx.X / DpiScale, WorkAreaPx.Y / DpiScale, WorkAreaPx.Width / DpiScale, WorkAreaPx.Height / DpiScale);
}

public static class MonitorService
{
    public static IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var list = new List<MonitorInfo>();
        Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr _, ref Native.RECT _, IntPtr _) =>
        {
            var mi = new Native.MONITORINFOEX { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.MONITORINFOEX>() };
            if (Native.GetMonitorInfo(h, ref mi))
            {
                double scale = 1;
                try
                {
                    if (Native.GetDpiForMonitor(h, 0, out var dx, out _) == 0) scale = dx / 96.0;
                }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                list.Add(new MonitorInfo(
                    mi.szDevice,
                    new Rect(mi.rcMonitor.Left, mi.rcMonitor.Top, mi.rcMonitor.Right - mi.rcMonitor.Left, mi.rcMonitor.Bottom - mi.rcMonitor.Top),
                    new Rect(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right - mi.rcWork.Left, mi.rcWork.Bottom - mi.rcWork.Top),
                    scale,
                    (mi.dwFlags & 1) != 0));
            }
            return true;
        }, IntPtr.Zero);
        return list.OrderByDescending(m => m.IsPrimary).ThenBy(m => m.BoundsPx.X).ToList();
    }
}
