using Orbit.Core.Models;

namespace Orbit.Core.Performance;

public sealed record SystemSample(double CpuPercent, double MemoryLoadPercent, bool OnBattery, int BatteryPercent, bool FullscreenAppActive);

/// <summary>
/// Chooses a performance mode from periodic samples with hysteresis: a downgrade needs
/// sustained pressure, an upgrade needs a longer calm period, and changes are rate-limited.
/// This prevents the profile from flickering.
/// </summary>
public sealed class AdaptiveGovernor
{
    private readonly PerformanceMode _preferred;
    private readonly TimeSpan _minHold;
    private DateTimeOffset _lastChange = DateTimeOffset.MinValue;
    private int _pressureStreak;
    private int _calmStreak;

    public PerformanceMode Current { get; private set; }

    public AdaptiveGovernor(PerformanceMode preferred, TimeSpan? minHold = null)
    {
        _preferred = preferred;
        Current = preferred;
        _minHold = minHold ?? TimeSpan.FromMinutes(2);
    }

    public PerformanceMode Observe(SystemSample s, DateTimeOffset now)
    {
        var pressure = s.CpuPercent > 70 || s.MemoryLoadPercent > 88 || s.FullscreenAppActive || (s.OnBattery && s.BatteryPercent < 25);
        var calm = s.CpuPercent < 35 && s.MemoryLoadPercent < 75 && !s.FullscreenAppActive && (!s.OnBattery || s.BatteryPercent > 40);

        _pressureStreak = pressure ? _pressureStreak + 1 : 0;
        _calmStreak = calm ? _calmStreak + 1 : 0;

        if (now - _lastChange < _minHold)
        {
            return Current;
        }

        if (_pressureStreak >= 3 && Current > PerformanceMode.Eco)
        {
            Current--;
            _lastChange = now;
            _pressureStreak = 0;
        }
        else if (_calmStreak >= 6 && Current < _preferred)
        {
            Current++;
            _lastChange = now;
            _calmStreak = 0;
        }
        return Current;
    }
}
