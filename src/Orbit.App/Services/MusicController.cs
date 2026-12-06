using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Music;

namespace Orbit.App.Services;

/// <summary>
/// ORBIT Music state shared by the player window, tray menu and Command actions. It outlives the window,
/// so music keeps playing while the player is minimized to the tray.
/// </summary>
public sealed class MusicController : IDisposable
{
    private const int MaxFolderFiles = 5000;
    private readonly OrbitHost _host;
    private int _consecutiveFailures;

    public MusicEngine Engine { get; } = new();
    public PlaylistNavigator Nav { get; } = new();
    public MusicSettings Settings => _host.Config.Music;

    /// <summary>Track, play/pause or mode changed.</summary>
    public event Action? StateChanged;
    public event Action? PlaylistChanged;

    public MusicController(OrbitHost host)
    {
        _host = host;
        var s = Settings;
        if (s.EqualizerGains.Length != Equalizer.Bands.Length) s.EqualizerGains = new double[Equalizer.Bands.Length];
        Nav.Load(s.Playlist, s.CurrentIndex);
        Nav.Shuffle = s.Shuffle;
        Nav.Repeat = s.Repeat;
        Engine.Volume = s.Volume;
        Engine.Balance = s.Balance;
        Engine.SetEqualizer(s.EqualizerEnabled, s.Preamp, s.EqualizerGains);
        Engine.TrackEnded += OnTrackEnded;
        Engine.Failed += OnFailed;
    }

    public bool IsPlaying => Engine.IsPlaying;
    public string? CurrentTitle => Nav.CurrentTrack is { } t ? PlaylistNavigator.DisplayName(t) : null;

    public void PlayIndex(int index)
    {
        if (index < 0 || index >= Nav.Tracks.Count) return;
        Nav.Current = index;
        var path = Nav.Tracks[index];
        if (!File.Exists(path))
        {
            OnFailed(Loc.T("music.missing"));
            return;
        }
        if (Engine.Play(path)) _consecutiveFailures = 0;
        Persist();
        StateChanged?.Invoke();
    }

    public void TogglePlay()
    {
        if (Engine.IsPlaying) Engine.Pause();
        else if (Engine.IsPaused) Engine.Resume();
        else if (Nav.Current >= 0) PlayIndex(Nav.Current);
        else if (Nav.Tracks.Count > 0) PlayIndex(0);
        StateChanged?.Invoke();
    }

    public void Stop()
    {
        Engine.Stop();
        StateChanged?.Invoke();
    }

    public void Next()
    {
        var n = Nav.Next(auto: false);
        if (n >= 0) PlayIndex(n);
    }

    /// <summary>Winamp behaviour: more than 3 s into a track, "previous" restarts it.</summary>
    public void Previous()
    {
        if (Engine.CurrentPath is not null && Engine.Position.TotalSeconds > 3)
        {
            Engine.Position = TimeSpan.Zero;
            return;
        }
        var p = Nav.Previous();
        if (p >= 0) PlayIndex(p);
    }

    public void SetVolume(double v)
    {
        Engine.Volume = v;
        Settings.Volume = Engine.Volume;
        _host.MarkDirty();
    }

    public void SetBalance(double b)
    {
        Engine.Balance = b;
        Settings.Balance = Engine.Balance;
        _host.MarkDirty();
    }

    public void SetShuffle(bool on)
    {
        Nav.Shuffle = Settings.Shuffle = on;
        _host.MarkDirty();
        StateChanged?.Invoke();
    }

    public void CycleRepeat()
    {
        Nav.Repeat = Settings.Repeat = Settings.Repeat switch { RepeatMode.Off => RepeatMode.All, RepeatMode.All => RepeatMode.One, _ => RepeatMode.Off };
        _host.MarkDirty();
        StateChanged?.Invoke();
    }

    public void ApplyEqualizer()
    {
        Engine.SetEqualizer(Settings.EqualizerEnabled, Settings.Preamp, Settings.EqualizerGains);
        _host.MarkDirty();
    }

    /// <summary>Adds files, folders (recursively, bounded) and M3U playlists. Returns how many tracks were added.</summary>
    public int Add(IEnumerable<string> paths)
    {
        var list = new List<string>();
        foreach (var p in paths)
        {
            try
            {
                if (Directory.Exists(p))
                {
                    var opts = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
                    list.AddRange(Directory.EnumerateFiles(p, "*", opts).Where(AudioFormats.IsAudio).Take(MaxFolderFiles).Order(StringComparer.OrdinalIgnoreCase));
                }
                else if (AudioFormats.IsPlaylist(p) && File.Exists(p) && new FileInfo(p).Length < 4 * 1024 * 1024)
                {
                    list.AddRange(M3u.Parse(File.ReadAllText(p), Path.GetDirectoryName(p) ?? string.Empty));
                }
                else if (AudioFormats.IsAudio(p))
                {
                    list.Add(Path.GetFullPath(p));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Log.Warn("music add: " + ex.Message);
            }
        }
        var n = Nav.Add(list);
        if (n > 0)
        {
            Persist();
            PlaylistChanged?.Invoke();
        }
        return n;
    }

    public void SavePlaylist(string path) => File.WriteAllText(path, M3u.Write(Nav.Tracks));

    public void Remove(int index)
    {
        var wasCurrent = index == Nav.Current;
        Nav.RemoveAt(index);
        if (wasCurrent) Engine.Stop();
        Persist();
        PlaylistChanged?.Invoke();
        StateChanged?.Invoke();
    }

    public void Move(int from, int to)
    {
        Nav.Move(from, to);
        Persist();
        PlaylistChanged?.Invoke();
    }

    public void Clear()
    {
        Engine.Stop();
        Nav.Clear();
        Persist();
        PlaylistChanged?.Invoke();
        StateChanged?.Invoke();
    }

    private void OnTrackEnded()
    {
        var n = Nav.Next(auto: true);
        if (n < 0)
        {
            Engine.Stop();
            StateChanged?.Invoke();
        }
        else
        {
            PlayIndex(n);
        }
    }

    private void OnFailed(string message)
    {
        Log.Warn("music: " + message);
        _host.ShowToast(Loc.T("music.failed", CurrentTitle ?? string.Empty));
        _consecutiveFailures++;
        // Skip unplayable tracks, but never loop forever over a playlist of broken files.
        if (_consecutiveFailures < Math.Min(Nav.Tracks.Count, 5))
        {
            var n = Nav.Next(auto: true);
            if (n >= 0 && n != Nav.Current) { PlayIndex(n); return; }
        }
        StateChanged?.Invoke();
    }

    private void Persist()
    {
        Settings.Playlist = [.. Nav.Tracks];
        Settings.CurrentIndex = Nav.Current;
        _host.MarkDirty();
    }

    public void Dispose()
    {
        Persist();
        Engine.Dispose();
    }
}
