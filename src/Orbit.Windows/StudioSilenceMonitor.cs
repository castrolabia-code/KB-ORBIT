using System.Diagnostics;
using System.Windows.Threading;
using Orbit.Core.Services;

namespace Orbit.Windows;

/// <summary>
/// Detects configured audio applications by process name. Reads process names only; never touches
/// other processes' priority, audio devices, ASIO or drivers. Checks every few seconds while enabled.
/// </summary>
public sealed class StudioSilenceMonitor : IDisposable
{
    private readonly DispatcherTimer _timer;
    private IReadOnlyList<string> _patterns = [];

    public bool Active { get; private set; }
    public string? ActiveProcess { get; private set; }
    public event Action<bool>? ActiveChanged;

    public StudioSilenceMonitor()
    {
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(4) };
        _timer.Tick += (_, _) => Check();
    }

    public void Configure(bool enabled, IEnumerable<string> executables)
    {
        _patterns = executables.ToList();
        if (enabled && _patterns.Count > 0)
        {
            _timer.Start();
            Check();
        }
        else
        {
            _timer.Stop();
            SetActive(false, null);
        }
    }

    private void Check()
    {
        string? match = null;
        var procs = Process.GetProcesses();
        try
        {
            foreach (var p in procs)
            {
                if (ProcessNameMatcher.Matches(p.ProcessName, _patterns))
                {
                    match = p.ProcessName;
                    break;
                }
            }
        }
        finally
        {
            foreach (var p in procs) p.Dispose();
        }
        SetActive(match is not null, match);
    }

    private void SetActive(bool active, string? process)
    {
        ActiveProcess = process;
        if (active == Active) return;
        Active = active;
        ActiveChanged?.Invoke(active);
    }

    public void Dispose() => _timer.Stop();
}
