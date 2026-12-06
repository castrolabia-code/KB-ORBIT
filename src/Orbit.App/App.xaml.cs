using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;
using Orbit.App.Services;
using Orbit.App.Views;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Performance;
using Orbit.Core.Services;
using Orbit.Windows;

namespace Orbit.App;

/// <summary>
/// Process lifecycle: single instance, crash detection, safe mode, windows per monitor, hotkeys,
/// fullscreen/display/session events and the guaranteed exits (tray, emergency hotkey).
/// </summary>
// Owned disposables are released in OnExit/OnClosed, the WPF lifecycle hooks for this type.
#pragma warning disable CA1001
public partial class App : Application
#pragma warning restore CA1001
{
    private const string MutexName = @"Local\KB-ORBIT-CastroLabs";
    private const string ActivateEventName = @"Local\KB-ORBIT-CastroLabs-Activate";

    public static App Instance => (App)Current;

    private Mutex? _mutex;
    private EventWaitHandle? _activate;
    private OrbitHost? _host;
    private readonly List<DesktopWindow> _desktops = [];
    private DockWindow? _dock;
    private CommandWindow? _command;
    private StudioWindow? _studio;
    private TrayIcon? _tray;
    private HotkeyManager? _hotkeys;
    private FullscreenWatcher? _fullscreen;
    private DispatcherTimer? _governorTimer;
    private DispatcherTimer? _trimTimer;
    private AdaptiveGovernor? _governor;
    private readonly SystemMetrics _metrics = new();
    private bool _exiting;

    public IReadOnlyDictionary<string, bool> HotkeyStatus { get; private set; } = new Dictionary<string, bool>();

    private OrbitHost Host => _host ?? throw new InvalidOperationException("not started");

    private const string ExitEventName = @"Local\KB-ORBIT-CastroLabs-exit";
    private EventWaitHandle? _exitRequest;

    /// <summary>
    /// After an update, an older ORBIT may still be running (or one started from another folder). A different
    /// build hands over: it is asked to close cleanly; a version too old to understand the request is closed
    /// only after the user agrees. Returns true when this process now owns the single-instance mutex.
    /// </summary>
    private static bool TakeOverOlderInstance(Mutex mutex)
    {
        var me = Environment.ProcessPath ?? string.Empty;
        var myVersion = AppInfo.Version;
        Process? other = null;
        string otherVersion = "?";
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(me)))
        {
            if (p.Id == Environment.ProcessId) { p.Dispose(); continue; }
            try
            {
                var path = p.MainModule?.FileName ?? string.Empty;
                var v = FileVersionInfo.GetVersionInfo(path).ProductVersion?.Split('+')[0] ?? "?";
                if (string.Equals(path, me, StringComparison.OrdinalIgnoreCase) && v == myVersion) { p.Dispose(); continue; }
                other = p;
                otherVersion = v;
                break;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
            {
                p.Dispose();
            }
        }
        if (other is null) return false;
        using (other)
        {
            try { using var ev = EventWaitHandle.OpenExisting(ExitEventName); ev.Set(); }
            catch (WaitHandleCannotBeOpenedException) { }
            if (Acquire(mutex, 6000)) return true;

            var es = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
            var text = es
                ? $"Hay otra versión de KB - ORBIT abierta ({otherVersion}). Esta es la {myVersion}.\n\n¿Cerrar la versión anterior y abrir esta?"
                : $"Another version of KB - ORBIT is running ({otherVersion}). This one is {myVersion}.\n\nClose the older version and open this one?";
            if (MessageBox.Show(text, "KB - ORBIT", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return false;
            try
            {
                other.Kill();
                other.WaitForExit(5000);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { }
            return Acquire(mutex, 5000);
        }
    }

    private static bool Acquire(Mutex mutex, int ms)
    {
        try { return mutex.WaitOne(ms); }
        catch (AbandonedMutexException) { return true; }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        EventManager.RegisterClassHandler(typeof(System.Windows.Controls.ContextMenu), System.Windows.Controls.ContextMenu.OpenedEvent,
            new RoutedEventHandler((sender, _) => { if (sender is FrameworkElement fe) WallpaperFlyout.DropIn(fe); }));
        var args = e.Args;
        var snapshotDir = ArgValue(args, "--snapshot");
        var safeMode = args.Contains("--safe-mode", StringComparer.OrdinalIgnoreCase);

        if (ArgValue(args, "--wait-pid") is { } waitPid && int.TryParse(waitPid, out var pid))
        {
            // Restart: let the previous instance finish its clean exit first.
            try { using var prev = Process.GetProcessById(pid); prev.WaitForExit(10000); }
            catch (ArgumentException) { }
        }

        if (snapshotDir is null)
        {
            _mutex = new Mutex(true, MutexName, out var created);
            if (!created && !TakeOverOlderInstance(_mutex))
            {
                // The same build is already running: ask it to show itself and leave.
                try { using var ev = EventWaitHandle.OpenExisting(ActivateEventName); ev.Set(); }
                catch (WaitHandleCannotBeOpenedException) { }
                Shutdown(0);
                return;
            }
            _exitRequest = new EventWaitHandle(false, EventResetMode.AutoReset, ExitEventName);
            var exitWatch = new Thread(() =>
            {
                if (_exitRequest.WaitOne() && !_exiting) Dispatcher.BeginInvoke(ExitOrbit);
            }) { IsBackground = true, Name = "orbit-exit-request" };
            exitWatch.Start();
            _activate = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            var t = new Thread(() =>
            {
                while (_activate.WaitOne())
                {
                    if (_exiting) return;
                    Dispatcher.BeginInvoke(() => { if (Minimized) RestoreOrbit(); else OpenCommand(); });
                }
            }) { IsBackground = true, Name = "orbit-activate" };
            t.Start();
        }

        var paths = snapshotDir is null
            ? StoragePaths.Resolve(AppContext.BaseDirectory)
            : new StoragePaths(Path.Combine(Path.GetTempPath(), "kb-orbit-snapshot-" + Environment.ProcessId), portable: true);
        paths.EnsureCreated();
        Log.Init(paths.LogsDir);
        Log.Info($"KB - ORBIT {AppInfo.Version} starting (safe={safeMode}, portable={paths.IsPortable}, snapshot={snapshotDir is not null})");

        DispatcherUnhandledException += OnUnhandled;
        AppDomain.CurrentDomain.UnhandledException += (_, ev) => Log.Error("fatal", ev.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ev) => { Log.Error("task", ev.Exception); ev.SetObserved(); };

        // Crash detection: a session marker left behind means the last run did not exit cleanly.
        var crashed = snapshotDir is null && File.Exists(paths.SessionMarker);
        if (args.Contains("--reset", StringComparer.OrdinalIgnoreCase) && File.Exists(paths.ConfigFile))
        {
            File.Move(paths.ConfigFile, paths.ConfigFile + ".reset-" + DateTime.Now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture), overwrite: true);
        }

        var store = new ConfigStore(paths.ConfigFile, new DefaultConfigFactory(snapshotDir is not null || CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "es" : "en"));
        var load = store.Load();
        var config = load.Config;
        Loc.Load(Path.Combine(AppContext.BaseDirectory, "i18n"), config.Language);
        if (load.Problem is not null) Log.Warn("config: " + load.Source + " " + load.Problem);

        if (crashed && !safeMode && snapshotDir is null)
        {
            Log.Warn("previous session ended unexpectedly");
            var choice = MessageBox.Show(Loc.T("crash.body"), "KB - ORBIT", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning, MessageBoxResult.Yes);
            if (choice == MessageBoxResult.Yes) safeMode = true;
            else if (choice == MessageBoxResult.Cancel) { Shutdown(0); return; }
        }

        _host = new OrbitHost(paths, config, safeMode);
        _host.ApplyAll();

        if (snapshotDir is not null)
        {
            Dispatcher.BeginInvoke(() => RunSnapshot(snapshotDir), DispatcherPriority.Loaded);
            return;
        }

        if (!safeMode) TryWrite(paths.SessionMarker, DateTime.UtcNow.ToString("O"));

        if (!config.FirstRunCompleted && !safeMode)
        {
            var welcome = new WelcomeWindow(_host);
            welcome.ShowDialog();
            config.FirstRunCompleted = true;
            _host.SaveNow();
        }

        BuildViews();
        _tray = new TrayIcon(_host);
        RegisterHotkeys();
        _fullscreen = new FullscreenWatcher();
        _fullscreen.FullscreenChanged += OnFullscreen;

        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        SystemEvents.PowerModeChanged += OnPowerChanged;
        SystemEvents.SessionSwitch += OnSessionSwitch;

        _host.RebuildSearchIndex();
        AutoCapsule();
        ReapplyServices();
        if (load.Source != ConfigLoadSource.Primary && load.Problem is not null) _host.ShowToast(Loc.T("toast.configRecovered"));
        if (safeMode) _host.ShowToast(Loc.T("toast.safeMode"));
        if (!args.Contains("--autostart", StringComparer.OrdinalIgnoreCase)) _host.Sound.Play(SoundEvents.Startup);

        // Release start-up allocations a few seconds after the UI settles.
        _trimTimer = new DispatcherTimer(DispatcherPriority.ApplicationIdle) { Interval = TimeSpan.FromSeconds(8) };
        _trimTimer.Tick += (_, _) =>
        {
            _trimTimer.Interval = TimeSpan.FromMinutes(10);
            GC.Collect(2, GCCollectionMode.Optimized, blocking: false, compacting: true);
            SystemMetrics.TrimWorkingSet();
        };
        _trimTimer.Start();
        Log.Info("started");
    }

    private static string? ArgValue(string[] args, string name)
    {
        var i = Array.FindIndex(args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }

    private static void TryWrite(string path, string content)
    {
        try { File.WriteAllText(path, content); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    // ------------------------------------------------------------------ views

    private void BuildViews()
    {
        var monitors = MonitorService.GetMonitors();
        if (monitors.Count == 0)
        {
            var wa = SystemParameters.WorkArea;
            monitors = [new MonitorInfo("primary", new Rect(0, 0, SystemParameters.PrimaryScreenWidth, SystemParameters.PrimaryScreenHeight), wa, 1.0, true)];
        }
        foreach (var m in monitors)
        {
            var w = new DesktopWindow(Host, m);
            _desktops.Add(w);
            w.Show();
        }
        _dock = new DockWindow(Host);
        if (Host.Config.Dock.Enabled) _dock.Show();
    }

    private void CloseViews()
    {
        foreach (var d in _desktops) d.Close();
        _desktops.Clear();
        _dock?.Close();
        _dock = null;
    }

    public void RebuildDesktops()
    {
        foreach (var d in _desktops) d.Close();
        _desktops.Clear();
        foreach (var m in MonitorService.GetMonitors())
        {
            var w = new DesktopWindow(Host, m);
            _desktops.Add(w);
            w.Show();
        }
    }

    /// <summary>After a language change every view is rebuilt so all strings update.</summary>
    public void RebuildAllViews()
    {
        var studioSection = _studio?.IsVisible == true ? "general" : null;
        _studio?.Close();
        _command?.Close();
        CloseViews();
        BuildViews();
        Host.RefreshOrbitEntries();
        if (studioSection is not null) OpenStudio(studioSection);
    }

    private void OnDisplayChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() =>
        {
            Log.Info("display settings changed");
            var monitors = MonitorService.GetMonitors();
            if (monitors.Count != _desktops.Count) { RebuildDesktops(); }
            else
            {
                for (var i = 0; i < monitors.Count; i++) _desktops[i].UpdateMonitor(monitors[i]);
            }
            _dock?.Rebuild();
        }, DispatcherPriority.Background);

    private void OnPowerChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume) Dispatcher.BeginInvoke(() => OnDisplayChanged(null, EventArgs.Empty));
    }

    private void OnSessionSwitch(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock) Dispatcher.BeginInvoke(() => Host.SaveNow());
    }

    private void OnFullscreen(bool active)
    {
        Host.SetFullscreen(active);
        _dock?.SetSuppressed(active);
    }

    // ------------------------------------------------------------------ public actions

    public void OpenCommand()
    {
        if (_command is { IsVisible: true }) { _command.Activate(); return; }
        _command = new CommandWindow(Host);
        _command.Closed += (_, _) => _command = null;
        _command.Show();
        _command.Activate();
    }

    public void OpenStudio(string? section = null)
    {
        if (_studio is { IsVisible: true })
        {
            if (section is not null) _studio.Select(section);
            _studio.Activate();
            return;
        }
        _studio = new StudioWindow(Host, section);
        _studio.Closed += (_, _) => { _studio = null; Host.SaveNow(); };
        _studio.Show();
        _studio.Activate();
    }

    private MusicController? _music;
    private MusicPlayerWindow? _musicWindow;

    /// <summary>Created on first use, so NAudio is not loaded unless the player is opened.</summary>
    public MusicController Music => _music ??= new MusicController(Host);
    public bool MusicActive => _music is not null && (_music.IsPlaying || _musicWindow is not null);

    public void OpenMusic()
    {
        if (_musicWindow is not null)
        {
            if (!_musicWindow.IsVisible) _musicWindow.Show();
            if (_musicWindow.WindowState == WindowState.Minimized) _musicWindow.WindowState = WindowState.Normal;
            _musicWindow.Activate();
            return;
        }
        _musicWindow = new MusicPlayerWindow(Music, Host);
        _musicWindow.Closed += (_, _) => _musicWindow = null;
        _musicWindow.Show();
        _musicWindow.Activate();
    }

    public void Toast(string message) => _host?.ShowToast(message);

    public bool Minimized { get; private set; }

    /// <summary>Hides the desktop layer and the dock; the tray icon (and the Command hotkey) bring ORBIT back.</summary>
    public void MinimizeOrbit()
    {
        if (Minimized || _host is null) return;
        Minimized = true;
        foreach (var d in _desktops) d.Hide();
        _dock?.SetMinimized(true);
        _host.SaveNow();
        _tray?.Notify("KB - ORBIT", Loc.T("toast.minimized"));
    }

    public void RestoreOrbit()
    {
        if (!Minimized) return;
        Minimized = false;
        foreach (var d in _desktops) d.ShowBehind();
        _dock?.SetMinimized(false);
    }

    public void OpenWidgets() => _desktops.FirstOrDefault(d => d.IsPrimary)?.OpenWidgets();

    public void ShowWelcome()
    {
        var w = new WelcomeWindow(Host);
        w.ShowDialog();
    }

    public void QuickCapsule()
    {
        Host.SaveNow();
        Host.Capsules.Create(Host.Config, DateTime.Now.ToString("g", CultureInfo.CurrentCulture));
        Host.Sound.Play(SoundEvents.Save);
        Host.ShowToast(Loc.T("toast.capsuleCreated"));
    }

    public void ToggleMute()
    {
        Host.Config.Sound.Enabled = !Host.Config.Sound.Enabled;
        Host.ApplySound();
        Host.MarkDirty();
        Host.ShowToast(Loc.T(Host.Config.Sound.Enabled ? "toast.soundOn" : "toast.soundOff"));
    }

    public void SetTheme(string id)
    {
        Host.Config.Appearance.ThemeId = id;
        Host.Config.Appearance.AccentOverride = null;
        Host.ApplyAppearance();
        Host.Sound.Play(SoundEvents.ThemeChange);
        Host.MarkDirty();
    }

    public void RunAction(string id)
    {
        switch (id)
        {
            case "ghost": Host.ToggleGhost(); break;
            case "newPanel": _desktops.FirstOrDefault(d => d.IsPrimary)?.NewPanel(); break;
            case "lock":
                Host.Config.Layout.LayoutLocked = !Host.Config.Layout.LayoutLocked;
                Host.Sound.Play(Host.Config.Layout.LayoutLocked ? SoundEvents.Lock : SoundEvents.Unlock);
                Host.NotifySpacesChanged();
                Host.MarkDirty();
                break;
            case "capsule": QuickCapsule(); break;
            case "widgets": OpenWidgets(); break;
            case "mute": ToggleMute(); break;
            case "minimize": MinimizeOrbit(); break;
            case "music": OpenMusic(); break;
            case "musicPlay": if (_music is null) OpenMusic(); Music.TogglePlay(); break;
            case "musicNext": Music.Next(); break;
            case "musicPrev": Music.Previous(); break;
            case "browser": BrowserLauncher.Open(false); break;
            case "browserPrivate": BrowserLauncher.Open(true); break;
            case "wallNext": Host.CycleWallpaper(1); break;
            case "wallPrev": Host.CycleWallpaper(-1); break;
            case "gallery": new GalleryWindow(Host).Show(); break;
            default: Log.Warn("unknown action " + id); break;
        }
    }

    /// <summary>Re-applies hotkeys, Studio Silence and the adaptive governor after their settings change.</summary>
    public void ReapplyServices()
    {
        if (_host is null) return;
        RegisterHotkeys();
        _host.StudioSilence.Configure(_host.Config.StudioSilence.Enabled && !_host.SafeMode, _host.Config.StudioSilence.Executables);
        if (_host.Config.Performance.AutoAdapt && !_host.SafeMode)
        {
            _governor = new AdaptiveGovernor(_host.Config.Performance.Mode);
            _governorTimer ??= new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(10) };
            _governorTimer.Tick -= GovernorTick;
            _governorTimer.Tick += GovernorTick;
            _governorTimer.Start();
        }
        else
        {
            _governorTimer?.Stop();
            _governor = null;
            _host.SetAdaptiveCap(null);
        }
    }

    private void GovernorTick(object? sender, EventArgs e)
    {
        if (_governor is null || _host is null) return;
        var m = _metrics.Sample();
        var sample = new SystemSample(m.CpuPercent ?? 0, m.MemoryPercent ?? 0, SystemMetrics.OnBattery(), m.BatteryPercent ?? 100, _fullscreen?.IsFullscreen == true);
        _host.SetAdaptiveCap(_governor.Observe(sample, DateTimeOffset.UtcNow));
    }

    private void RegisterHotkeys()
    {
        if (_host is null) return;
        _hotkeys?.Dispose();
        _hotkeys = new HotkeyManager();
        var h = _host.Config.Hotkeys;
        var status = new Dictionary<string, bool>
        {
            // The emergency exit is registered first so that it wins any conflict.
            ["emergency"] = _hotkeys.Register("emergency", h.EmergencyExit, ExitOrbit).Success,
            ["command"] = _hotkeys.Register("command", h.Command, OpenCommand).Success,
            ["ghost"] = _hotkeys.Register("ghost", h.Ghost, _host.ToggleGhost).Success,
            ["studio"] = _hotkeys.Register("studio", h.Studio, () => OpenStudio()).Success,
            ["widgets"] = _hotkeys.Register("widgets", h.Widgets, OpenWidgets).Success,
            ["next"] = _hotkeys.Register("next", h.NextSpace, () => _host.SwitchRelative(1)).Success,
            ["prev"] = _hotkeys.Register("prev", h.PreviousSpace, () => _host.SwitchRelative(-1)).Success,
        };
        foreach (var (k, ok) in status) if (!ok) Log.Warn("hotkey not registered: " + k);
        HotkeyStatus = status;
    }

    private void AutoCapsule()
    {
        try
        {
            var last = Host.Capsules.List().Where(c => c.Automatic).Select(c => c.CreatedUtc).DefaultIfEmpty(DateTimeOffset.MinValue).Max();
            if (DateTimeOffset.UtcNow - last > TimeSpan.FromDays(1))
            {
                Host.Capsules.Create(Host.Config, Loc.T("capsule.daily"), automatic: true);
                Host.Capsules.PruneAutomatic(10);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Warn("auto capsule failed: " + ex.Message);
        }
    }

    // ------------------------------------------------------------------ exit

    public void Restart(string? args)
    {
        var exe = Environment.ProcessPath;
        if (exe is not null)
        {
            // The new process waits for this one to exit (and release the mutex) before starting.
            var a = $"--wait-pid {Environment.ProcessId} {args}".Trim();
            using var _ = Process.Start(new ProcessStartInfo(exe) { Arguments = a, UseShellExecute = false });
        }
        ExitOrbit();
    }

    /// <summary>Clean exit: always reachable (tray, emergency hotkey, menus). Never blocks on UI.</summary>
    public void ExitOrbit()
    {
        if (_exiting) return;
        _exiting = true;
        Log.Info("exit requested");
        try { _host?.SaveNow(); } catch (Exception ex) { Log.Error("save on exit", ex); }
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        SystemEvents.PowerModeChanged -= OnPowerChanged;
        SystemEvents.SessionSwitch -= OnSessionSwitch;
        try
        {
            _hotkeys?.Dispose();
            _fullscreen?.Dispose();
            _tray?.Dispose();
            _music?.Dispose();
            _governorTimer?.Stop();
            _trimTimer?.Stop();
            if (_host is not null)
            {
                _host.SaveNow();
                _host.Dispose();
                if (File.Exists(_host.Paths.SessionMarker)) File.Delete(_host.Paths.SessionMarker);
            }
        }
        catch (Exception ex)
        {
            Log.Error("shutdown", ex);
        }
        _activate?.Set();
        _activate?.Dispose();
        try { _mutex?.ReleaseMutex(); } catch (ApplicationException) { }
        _mutex?.Dispose();
        Log.Info("exited");
        base.OnExit(e);
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("unhandled UI exception", e.Exception);
        // Recover from isolated UI failures; the session marker stays so repeated crashes lead to safe mode.
        e.Handled = true;
        try { _host?.ShowToast(Loc.T("toast.recovered")); } catch (Exception) { }
    }
}
