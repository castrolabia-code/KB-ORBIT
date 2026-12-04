using System.Net.NetworkInformation;

namespace Orbit.Windows;

public sealed record MetricsSnapshot(
    double? CpuPercent,
    double? MemoryPercent,
    double? MemoryUsedGb,
    double? MemoryTotalGb,
    double? DiskFreePercent,
    string? DiskName,
    int? BatteryPercent,
    bool? Charging,
    bool? NetworkUp,
    double? GpuPercent);

/// <summary>
/// Real system readings from documented APIs. Values that cannot be obtained reliably are null and
/// shown as "not available" in the UI. GPU load is intentionally null in this version (see docs).
/// </summary>
public sealed class SystemMetrics
{
    private ulong _lastIdle, _lastKernel, _lastUser;

    public MetricsSnapshot Sample()
    {
        double? cpu = null;
        if (Native.GetSystemTimes(out var idle, out var kernel, out var user))
        {
            if (_lastKernel != 0)
            {
                var di = idle.Value - _lastIdle;
                var dk = kernel.Value - _lastKernel;
                var du = user.Value - _lastUser;
                var total = dk + du;
                if (total > 0) cpu = Math.Clamp(100.0 * (total - di) / total, 0, 100);
            }
            _lastIdle = idle.Value; _lastKernel = kernel.Value; _lastUser = user.Value;
        }

        double? memPct = null, usedGb = null, totalGb = null;
        var m = new Native.MEMORYSTATUSEX { dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.MEMORYSTATUSEX>() };
        if (Native.GlobalMemoryStatusEx(ref m))
        {
            memPct = m.dwMemoryLoad;
            totalGb = m.ullTotalPhys / 1073741824.0;
            usedGb = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
        }

        double? diskFree = null;
        string? diskName = null;
        try
        {
            var sysDrive = Path.GetPathRoot(Environment.SystemDirectory);
            if (sysDrive is not null)
            {
                var d = new DriveInfo(sysDrive);
                if (d.IsReady && d.TotalSize > 0)
                {
                    diskFree = 100.0 * d.AvailableFreeSpace / d.TotalSize;
                    diskName = d.Name.TrimEnd('\\');
                }
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }

        int? battery = null;
        bool? charging = null;
        if (Native.GetSystemPowerStatus(out var ps) && (ps.BatteryFlag & 128) == 0 && ps.BatteryLifePercent <= 100)
        {
            battery = ps.BatteryLifePercent;
            charging = ps.ACLineStatus == 1;
        }

        bool? net = null;
        try { net = NetworkInterface.GetIsNetworkAvailable(); } catch (NetworkInformationException) { }

        return new MetricsSnapshot(cpu, memPct, usedGb, totalGb, diskFree, diskName, battery, charging, net, null);
    }

    public static bool OnBattery() => Native.GetSystemPowerStatus(out var ps) && ps.ACLineStatus == 0;

    /// <summary>Returns unused pages to the OS after start-up (does not affect performance-critical paths).</summary>
    public static void TrimWorkingSet()
    {
        using var p = System.Diagnostics.Process.GetCurrentProcess();
        Native.SetProcessWorkingSetSize(p.Handle, new IntPtr(-1), new IntPtr(-1));
    }
}
