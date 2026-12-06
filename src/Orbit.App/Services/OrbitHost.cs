using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Performance;
using Orbit.Core.Search;
using Orbit.Core.Services;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Services;

/// <summary>
/// Composition root and single source of truth for the running session.
/// Views talk to the host; the host owns configuration, persistence, sound, launching and search.
/// </summary>
public sealed class OrbitHost : IDisposable
{
    private readonly DispatcherTimer _saveTimer;
    private bool _studioSilenceActive;
    private bool _fullscreenActive;

    public OrbitHost(StoragePaths paths, OrbitConfig config, bool safeMode)
    {
        Paths = paths;
        Config = config;
        SafeMode = safeMode;
        Store = new ConfigStore(paths.ConfigFile, new DefaultConfigFactory(config.Language));
        Capsules = new TimeCapsule(paths.CapsulesDir);
        Themes = new ThemeManager(Application.Current.Resources);
        Themes.LoadFrom(Path.Combine(AppContext.BaseDirectory, "Themes"), paths.ThemesDir);
        Sound = new SoundEngine(Path.Combine(AppContext.BaseDirectory, "Sounds"));
        Launcher = new ShellLauncher();
        Search = new SearchIndex();
        StudioSilence = new StudioSilenceMonitor();
        StudioSilence.ActiveChanged += active =>
        {
            _studioSilenceActive = active;
            Log.Info("Studio Silence " + (active ? "on: " + StudioSilence.ActiveProcess : "off"));
            ApplyAppearance();
            StudioSilenceChanged?.Invoke(active);
        };
        _saveTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
        _saveTimer.Tick += (_, _) => SaveNow();
    }

    public StoragePaths Paths { get; }
    public OrbitConfig Config { get; private set; }
    public ConfigStore Store { get; }
    public TimeCapsule Capsules { get; }
    public ThemeManager Themes { get; }
    public SoundEngine Sound { get; }
    public ShellLauncher Launcher { get; }
    public SearchIndex Search { get; }
    public StudioSilenceMonitor StudioSilence { get; }
    public bool SafeMode { get; }
    public bool Ghost { get; private set; }
    public bool StudioSilenceActive => _studioSilenceActive;
    public EffectProfile Effects { get; private set; } = EffectProfile.Resolve(PerformanceMode.Balanced, new AppearanceSettings());

    public event Action? SpacesChanged;
    public event Action? ActiveSpaceChanged;
    public event Action? AppearanceChanged;
    public event Action? DockChanged;
    public event Action<bool>? GhostChanged;
    public event Action<bool>? StudioSilenceChanged;
    public event Action<string, Action?>? Toast;
    public event Action? ConfigReplaced;

    // ------------------------------------------------------------------ persistence

    /// <summary>Schedules a debounced atomic save (coalesces bursts of edits).</summary>
    public void MarkDirty()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            Store.Save(Config);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Error("Save failed", ex);
            ShowToast(Loc.T("toast.saveFailed"));
        }
    }

    /// <summary>Replaces the whole configuration (Time Capsule restore, reset, import).</summary>
    public void ReplaceConfig(OrbitConfig config)
    {
        ConfigValidator.Sanitize(config);
        Config = config;
        SaveNow();
        ApplyAll();
        ConfigReplaced?.Invoke();
    }

    // ------------------------------------------------------------------ appearance

    /// <summary>Upper bound chosen by the adaptive governor (null when auto-adapt is off).</summary>
    public PerformanceMode? AdaptiveCap { get; private set; }

    public PerformanceMode EffectiveMode
    {
        get
        {
            if (SafeMode) return PerformanceMode.Eco;
            var m = Config.ActiveSpace?.Performance ?? Config.Performance.Mode;
            return AdaptiveCap is { } cap && cap < m ? cap : m;
        }
    }

    public void SetAdaptiveCap(PerformanceMode? cap)
    {
        if (AdaptiveCap == cap) return;
        AdaptiveCap = cap;
        Log.Info("adaptive cap: " + (cap?.ToString() ?? "none"));
        ApplyAppearance();
    }

    public void ApplyAll()
    {
        ApplyAppearance();
        ApplySound();
        StudioSilence.Configure(Config.StudioSilence.Enabled && !SafeMode, Config.StudioSilence.Executables);
        SpacesChanged?.Invoke();
        DockChanged?.Invoke();
    }

    public void ApplyAppearance()
    {
        var a = Config.Appearance;
        var reduced = a.ReducedMotion || !SystemParameters.ClientAreaAnimation;
        var appearance = reduced == a.ReducedMotion ? a : CloneWith(a, reduced);
        Effects = EffectProfile.Resolve(EffectiveMode, appearance, _studioSilenceActive);
        var themeId = Config.ActiveSpace?.ThemeId ?? a.ThemeId;
        Themes.Apply(Themes.Get(themeId), appearance, Effects);
        Sound.Suppressed = SafeMode || !Effects.SoundsAllowed || _fullscreenActive || (Config.ActiveSpace?.SoundsEnabled == false);
        AppearanceChanged?.Invoke();
    }

    private static AppearanceSettings CloneWith(AppearanceSettings a, bool reduced)
    {
        var c = ConfigCloner.DeepClone(a);
        c.ReducedMotion = reduced;
        return c;
    }

    public void ApplySound() => Sound.Apply(Config.Sound);

    /// <summary>True while a fullscreen app (game, video, presentation) owns the screen.</summary>
    public bool FullscreenActive => _fullscreenActive;
    public event Action<bool>? FullscreenChanged;

    public void SetFullscreen(bool active)
    {
        _fullscreenActive = active;
        FullscreenChanged?.Invoke(active);
        Sound.Suppressed = SafeMode || !Effects.SoundsAllowed || active;
    }

    public static string WallpaperDir => Path.Combine(AppContext.BaseDirectory, "Wallpapers");

    /// <summary>Raised when a space's wallpaper changes without a theme change.</summary>
    public event Action? WallpaperChanged;

    /// <summary>Built-in wallpapers (file names), neon collection first.</summary>
    public IReadOnlyList<string> BuiltInWallpapers() =>
        Directory.Exists(WallpaperDir)
            ? Directory.GetFiles(WallpaperDir, "*.jpg").Select(Path.GetFileName).OfType<string>()
                .Where(n => !n.StartsWith("thumb-", StringComparison.OrdinalIgnoreCase))
                .OrderBy(n => n.StartsWith("neon-", StringComparison.OrdinalIgnoreCase) ? 0 : 1).ThenBy(n => n, StringComparer.OrdinalIgnoreCase).ToList()
            : [];

    public void SetWallpaper(OrbitSpace space, string? value)
    {
        space.Wallpaper = value;
        WallpaperChanged?.Invoke();
        MarkDirty();
    }

    /// <summary>Steps the active space through the built-in wallpapers.</summary>
    public void CycleWallpaper(int delta)
    {
        var list = BuiltInWallpapers();
        if (list.Count == 0) return;
        var current = Path.GetFileName(WallpaperPath(ActiveSpace));
        var i = list.ToList().FindIndex(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase));
        var next = list[((i < 0 ? 0 : i + delta) % list.Count + list.Count) % list.Count];
        SetWallpaper(ActiveSpace, "wp:" + next);
    }

    public string WallpaperPath(OrbitSpace? space)
    {
        var custom = space?.Wallpaper;
        if (custom is not null && custom.StartsWith("wp:", StringComparison.Ordinal))
        {
            var builtIn = Path.Combine(WallpaperDir, Path.GetFileName(custom[3..]));
            if (File.Exists(builtIn)) return builtIn;
            custom = null;
        }
        if (!string.IsNullOrWhiteSpace(custom) && !custom.StartsWith("builtin:", StringComparison.Ordinal) && File.Exists(custom))
        {
            return custom;
        }
        var themeId = custom is not null && custom.StartsWith("builtin:", StringComparison.Ordinal)
            ? custom["builtin:".Length..]
            : space?.ThemeId ?? Config.Appearance.ThemeId;
        var theme = Themes.Get(themeId);
        return Path.Combine(AppContext.BaseDirectory, "Wallpapers", theme.Wallpaper);
    }

    // ------------------------------------------------------------------ spaces

    public OrbitSpace ActiveSpace => Config.ActiveSpace!;

    public void SwitchSpace(OrbitSpace space)
    {
        if (space.Id == Config.ActiveSpaceId) return;
        var themeChanges = (space.ThemeId ?? Config.Appearance.ThemeId) != (ActiveSpace.ThemeId ?? Config.Appearance.ThemeId)
                           || space.Performance != ActiveSpace.Performance;
        Config.ActiveSpaceId = space.Id;
        if (themeChanges) ApplyAppearance();
        Sound.Play(SoundEvents.SpaceSwitch);
        ActiveSpaceChanged?.Invoke();
        MarkDirty();
    }

    public void SwitchRelative(int delta)
    {
        var visible = Config.Spaces.Where(s => !s.Hidden).ToList();
        if (visible.Count < 2) return;
        var i = visible.FindIndex(s => s.Id == Config.ActiveSpaceId);
        SwitchSpace(visible[(i + delta + visible.Count) % visible.Count]);
    }

    public void NotifySpacesChanged()
    {
        ConfigValidator.Sanitize(Config);
        SpacesChanged?.Invoke();
        MarkDirty();
    }

    public void NotifyDockChanged()
    {
        DockChanged?.Invoke();
        MarkDirty();
    }

    // ------------------------------------------------------------------ ghost

    public void SetGhost(bool on)
    {
        if (Ghost == on) return;
        Ghost = on;
        Sound.Play(SoundEvents.Ghost);
        GhostChanged?.Invoke(on);
    }

    public void ToggleGhost() => SetGhost(!Ghost);

    // ------------------------------------------------------------------ launching

    public void Launch(OrbitItem item)
    {
        if (item.Kind == ItemKind.LaunchGroup)
        {
            var group = Config.LaunchGroups.FirstOrDefault(g => g.Id == item.Target);
            if (group is not null) _ = RunGroupAsync(group);
            return;
        }

        var result = Launcher.Launch(item);
        if (result.Outcome == LaunchOutcome.NeedsConfirmation)
        {
            var ok = Views.OrbitDialog.Confirm(Loc.T("launch.confirmTitle"), Loc.T("launch.confirmBody", item.DisplayName, item.Target), Loc.T("launch.confirmRun"));
            if (!ok) return;
            item.TrustedByUser = true; // remembered only for this exact reference
            result = Launcher.Launch(item, userConfirmed: true);
            MarkDirty();
        }

        switch (result.Outcome)
        {
            case LaunchOutcome.Started:
                Sound.Play(SoundEvents.Confirm);
                item.UseCount++;
                item.LastUsedUtc = DateTimeOffset.UtcNow;
                RecordRecent(item);
                MarkDirty();
                break;
            case LaunchOutcome.NotFound:
                Sound.Play(SoundEvents.Error);
                ShowToast(Loc.T("toast.notFound", item.DisplayName));
                break;
            case LaunchOutcome.Denied:
                Sound.Play(SoundEvents.Error);
                ShowToast(Loc.T("toast.denied", item.DisplayName));
                Log.Warn($"Launch denied ({result.Detail}) for item kind {item.Kind}");
                break;
            case LaunchOutcome.Failed when result.Detail != "cancelled":
                Sound.Play(SoundEvents.Error);
                ShowToast(Loc.T("toast.failed", item.DisplayName));
                Log.Warn("Launch failed: " + result.Detail);
                break;
        }
    }

    public async Task RunGroupAsync(LaunchGroup group)
    {
        if (group.ConfirmBeforeLaunch && !Views.OrbitDialog.Confirm(group.Name, Loc.T("launch.groupConfirm", group.Steps.Count), Loc.T("common.start")))
        {
            return;
        }
        Sound.Play(SoundEvents.Confirm);
        ShowToast(Loc.T("toast.groupStarting", group.Name));
        var results = await Launcher.RunGroupAsync(group).ConfigureAwait(true);
        var failed = results.Count(r => r.Result.Outcome != LaunchOutcome.Started);
        if (failed > 0)
        {
            Sound.Play(SoundEvents.Error);
            ShowToast(Loc.T("toast.groupPartial", group.Name, failed));
            foreach (var r in results.Where(r => r.Result.Outcome != LaunchOutcome.Started))
            {
                Log.Warn($"Launch group step {r.Result.Outcome}: {r.Result.Detail}");
            }
        }
    }

    private void RecordRecent(OrbitItem item)
    {
        if (!Config.Privacy.RecentHistoryEnabled) return;
        Config.Recent.RemoveAll(r => string.Equals(r.Target, item.Target, StringComparison.OrdinalIgnoreCase));
        Config.Recent.Insert(0, new RecentEntry { Target = item.Target, DisplayName = item.DisplayName, Kind = item.Kind, WhenUtc = DateTimeOffset.UtcNow });
        if (Config.Recent.Count > Config.Privacy.RecentHistoryLimit)
        {
            Config.Recent.RemoveRange(Config.Privacy.RecentHistoryLimit, Config.Recent.Count - Config.Privacy.RecentHistoryLimit);
        }
    }

    public void ShowToast(string message, Action? undo = null) => Toast?.Invoke(message, undo);

    // ------------------------------------------------------------------ search

    public void RebuildSearchIndex()
    {
        Task.Run(() =>
        {
            try
            {
                var sw = Stopwatch.StartNew();
                Search.Replace(SearchCategory.Application, ShortcutScanner.ScanStartMenu());
                Search.Replace(SearchCategory.Recent, RecentDocuments());
                Log.Info($"Search index: {Search.Count} entries in {sw.ElapsedMilliseconds} ms");
            }
            catch (Exception ex)
            {
                Log.Error("Search index build failed", ex);
            }
        });
        RefreshOrbitEntries();
    }

    /// <summary>Indexes ORBIT's own objects (cheap; runs on the UI thread after edits).</summary>
    public void RefreshOrbitEntries()
    {
        var items = new List<SearchEntry>();
        foreach (var s in Config.Spaces)
        {
            items.Add(new SearchEntry(s.Name, Loc.T("search.space"), SearchCategory.Space, "space:" + s.Id, ItemKind.SystemTool, s.Glyph));
            foreach (var p in s.Panels)
            {
                foreach (var i in p.Items)
                {
                    var cat = i.Kind switch { ItemKind.Folder => SearchCategory.Folder, ItemKind.File => SearchCategory.Document, _ => SearchCategory.Shortcut };
                    items.Add(new SearchEntry(i.DisplayName, $"{s.Name} › {p.Title}", cat, i.Target, i.Kind, i.Glyph));
                }
            }
        }
        Search.Replace(SearchCategory.Shortcut, items.Where(i => i.Category == SearchCategory.Shortcut));
        Search.Replace(SearchCategory.Folder, items.Where(i => i.Category == SearchCategory.Folder));
        Search.Replace(SearchCategory.Document, items.Where(i => i.Category == SearchCategory.Document));
        Search.Replace(SearchCategory.Space, items.Where(i => i.Category == SearchCategory.Space));

        var tools = Orbit.Core.Security.SystemTools.Map.Keys.Select(k =>
            new SearchEntry(Loc.T("tool." + k), Loc.T("search.windowsTool"), SearchCategory.SystemTool, k, ItemKind.SystemTool, null, [k.Split(':')[1]]));
        Search.Replace(SearchCategory.SystemTool, tools);

        var settings = new (string Key, string Section, string Glyph)[]
        {
            ("studio.nav.appearance", "appearance", Glyphs.Palette), ("studio.nav.spaces", "spaces", Glyphs.Space),
            ("studio.nav.dock", "dock", Glyphs.Window), ("studio.nav.layout", "layout", Glyphs.Grid),
            ("studio.nav.widgets", "widgets", Glyphs.Widgets), ("studio.nav.sound", "sound", Glyphs.Volume),
            ("studio.nav.performance", "performance", Glyphs.Speed), ("studio.nav.silence", "silence", Glyphs.Music),
            ("studio.nav.hotkeys", "hotkeys", Glyphs.Keyboard), ("studio.nav.launch", "launch", Glyphs.Rocket),
            ("studio.nav.organize", "organize", Glyphs.Organize), ("studio.nav.capsule", "capsule", Glyphs.History),
            ("studio.nav.privacy", "privacy", Glyphs.Shield), ("studio.nav.general", "general", Glyphs.Settings),
            ("studio.nav.about", "about", Glyphs.Info),
        };
        Search.Replace(SearchCategory.Setting, settings.Select(s =>
            new SearchEntry("Studio › " + Loc.T(s.Key), Loc.T("search.setting"), SearchCategory.Setting, "studio:" + s.Section, ItemKind.SystemTool, s.Glyph)));

        var actions = new (string Key, string Id, string Glyph)[]
        {
            ("action.ghost", "action:ghost", Glyphs.Ghost), ("action.newPanel", "action:newPanel", Glyphs.Add),
            ("action.lockLayout", "action:lock", Glyphs.Lock), ("action.capsule", "action:capsule", Glyphs.Save),
            ("action.widgets", "action:widgets", Glyphs.Widgets), ("action.mute", "action:mute", Glyphs.Mute),
            ("action.gallery", "action:gallery", Glyphs.Palette), ("action.minimize", "action:minimize", Glyphs.Minimize),
            ("action.wallNext", "action:wallNext", Glyphs.Forward), ("action.wallPrev", "action:wallPrev", Glyphs.Back),
            ("action.music", "action:music", Glyphs.Music), ("action.musicPlay", "action:musicPlay", Glyphs.Play),
            ("action.musicNext", "action:musicNext", Glyphs.Next), ("action.musicPrev", "action:musicPrev", Glyphs.Previous),
            ("action.browser", "action:browser", Glyphs.Globe), ("action.browserPrivate", "action:browserPrivate", Glyphs.Private),
        };
        Search.Replace(SearchCategory.Action, actions.Select(a =>
            new SearchEntry(Loc.T(a.Key), Loc.T("search.action"), SearchCategory.Action, a.Id, ItemKind.SystemTool, a.Glyph)));
    }

    /// <summary>Recent documents as recorded by Windows itself (local .lnk files in the user's Recent folder; bounded).</summary>
    private static IEnumerable<SearchEntry> RecentDocuments()
    {
        var dir = Environment.GetFolderPath(Environment.SpecialFolder.Recent);
        if (!Directory.Exists(dir)) return [];
        try
        {
            return new DirectoryInfo(dir).EnumerateFiles("*.lnk")
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Take(300)
                .Select(f => new SearchEntry(Path.GetFileNameWithoutExtension(f.Name), Loc.T("search.recentWindows"), SearchCategory.Recent, f.FullName, ItemKind.Shortcut))
                .ToList();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    public void Dispose()
    {
        SaveNow();
        StudioSilence.Dispose();
        Sound.Dispose();
    }
}
