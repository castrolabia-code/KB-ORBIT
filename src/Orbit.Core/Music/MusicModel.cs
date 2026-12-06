namespace Orbit.Core.Music;

public enum RepeatMode { Off, All, One }

/// <summary>Persisted state of ORBIT Music (playlist, volume, equalizer, window).</summary>
public sealed class MusicSettings
{
    public List<string> Playlist { get; set; } = [];
    public int CurrentIndex { get; set; } = -1;
    public double Volume { get; set; } = 0.7;
    public double Balance { get; set; }
    public bool Shuffle { get; set; }
    public RepeatMode Repeat { get; set; } = RepeatMode.All;
    public bool EqualizerEnabled { get; set; }
    /// <summary>Gain per band in dB (-12..+12), one value per <see cref="Equalizer.Bands"/> entry.</summary>
    public double[] EqualizerGains { get; set; } = new double[Equalizer.Bands.Length];
    public double Preamp { get; set; }
    public bool MiniMode { get; set; }
    public bool AlwaysOnTop { get; set; } = true;
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }
    public bool MediaKeys { get; set; } = true;
}

public static class Equalizer
{
    /// <summary>Classic 10-band centre frequencies (Hz).</summary>
    public static readonly double[] Bands = [60, 170, 310, 600, 1000, 3000, 6000, 12000, 14000, 16000];
    public const double MaxGain = 12;

    public static readonly IReadOnlyDictionary<string, double[]> Presets = new Dictionary<string, double[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["flat"] = [0, 0, 0, 0, 0, 0, 0, 0, 0, 0],
        ["rock"] = [5, 3, -2, -4, -1, 2, 5, 6, 6, 6],
        ["pop"] = [-1, 3, 5, 5, 3, 0, -1, -1, -1, -1],
        ["electronic"] = [6, 5, 1, 0, -2, 2, 1, 2, 5, 6],
        ["bass"] = [8, 7, 5, 2, 0, 0, 0, 0, 0, 0],
        ["treble"] = [0, 0, 0, 0, 0, 2, 5, 8, 9, 9],
        ["vocal"] = [-3, -2, 0, 3, 5, 5, 3, 1, 0, -2],
        ["classical"] = [0, 0, 0, 0, 0, 0, -4, -4, -4, -6],
    };

    public static double Clamp(double gain) => Math.Clamp(gain, -MaxGain, MaxGain);
}

/// <summary>Supported audio formats (decoded by Windows Media Foundation).</summary>
public static class AudioFormats
{
    public static readonly string[] Extensions = [".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac", ".aiff", ".aif"];

    public static bool IsAudio(string path) =>
        Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static readonly string[] PlaylistExtensions = [".m3u", ".m3u8"];

    public static bool IsPlaylist(string path) =>
        PlaylistExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}

/// <summary>Reads and writes M3U / M3U8 playlists. Relative entries resolve against the playlist's folder.</summary>
public static class M3u
{
    public const int MaxEntries = 10_000;

    public static List<string> Parse(string text, string baseDirectory)
    {
        var result = new List<string>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim().Trim('\uFEFF');
            if (line.Length == 0 || line.StartsWith('#')) continue;
            if (line.Contains("://", StringComparison.Ordinal)) continue; // streams are not supported
            string full;
            try
            {
                full = Path.IsPathRooted(line) ? Path.GetFullPath(line) : Path.GetFullPath(Path.Combine(baseDirectory, line));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                continue;
            }
            if (!AudioFormats.IsAudio(full)) continue;
            result.Add(full);
            if (result.Count >= MaxEntries) break;
        }
        return result;
    }

    public static string Write(IEnumerable<string> paths)
    {
        var sb = new System.Text.StringBuilder("#EXTM3U\n");
        foreach (var p in paths) sb.Append(p).Append('\n');
        return sb.ToString();
    }
}

/// <summary>
/// Playlist navigation: order, shuffle (a fresh permutation per pass, never repeating the current track first),
/// repeat modes and track removal that keeps the current track stable.
/// </summary>
public sealed class PlaylistNavigator
{
    private readonly Random _rng;
    private List<int> _shuffleOrder = [];

    public PlaylistNavigator(int? seed = null) => _rng = seed is null ? new Random() : new Random(seed.Value);

    public List<string> Tracks { get; } = [];
    public int Current { get; set; } = -1;
    public bool Shuffle { get; set; }
    public RepeatMode Repeat { get; set; } = RepeatMode.All;

    public string? CurrentTrack => Current >= 0 && Current < Tracks.Count ? Tracks[Current] : null;

    public void Load(IEnumerable<string> tracks, int current)
    {
        Tracks.Clear();
        Tracks.AddRange(tracks);
        Current = Tracks.Count == 0 ? -1 : Math.Clamp(current, -1, Tracks.Count - 1);
        _shuffleOrder.Clear();
    }

    /// <summary>Adds tracks (skipping duplicates) and returns how many were added.</summary>
    public int Add(IEnumerable<string> paths)
    {
        var set = new HashSet<string>(Tracks, StringComparer.OrdinalIgnoreCase);
        var n = 0;
        foreach (var p in paths)
        {
            if (Tracks.Count >= M3u.MaxEntries) break;
            if (set.Add(p)) { Tracks.Add(p); n++; }
        }
        if (n > 0) _shuffleOrder.Clear();
        if (Current < 0 && Tracks.Count > 0) Current = 0;
        return n;
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= Tracks.Count) return;
        Tracks.RemoveAt(index);
        if (index < Current) Current--;
        else if (index == Current && Current >= Tracks.Count) Current = Tracks.Count - 1;
        _shuffleOrder.Clear();
    }

    public void Move(int from, int to)
    {
        if (from < 0 || from >= Tracks.Count || to < 0 || to >= Tracks.Count || from == to) return;
        var t = Tracks[from];
        Tracks.RemoveAt(from);
        Tracks.Insert(to, t);
        if (Current == from) Current = to;
        else if (from < Current && to >= Current) Current--;
        else if (from > Current && to <= Current) Current++;
        _shuffleOrder.Clear();
    }

    public void Clear()
    {
        Tracks.Clear();
        Current = -1;
        _shuffleOrder.Clear();
    }

    /// <summary>Index of the track to play after the current one ends (auto = true) or on "next" (auto = false). -1 = stop.</summary>
    public int Next(bool auto)
    {
        if (Tracks.Count == 0) return -1;
        if (auto && Repeat == RepeatMode.One && Current >= 0) return Current;
        if (Shuffle)
        {
            if (Tracks.Count == 1) return auto && Repeat == RepeatMode.Off ? -1 : 0;
            EnsureShuffle();
            var pos = _shuffleOrder.IndexOf(Current);
            if (pos + 1 < _shuffleOrder.Count) return _shuffleOrder[pos + 1];
            if (auto && Repeat == RepeatMode.Off) return -1;
            Reshuffle(Current);
            return _shuffleOrder[0];
        }
        if (Current + 1 < Tracks.Count) return Current + 1;
        return auto && Repeat == RepeatMode.Off ? -1 : 0;
    }

    public int Previous()
    {
        if (Tracks.Count == 0) return -1;
        if (Shuffle)
        {
            EnsureShuffle();
            var pos = _shuffleOrder.IndexOf(Current);
            return pos > 0 ? _shuffleOrder[pos - 1] : Math.Max(Current, 0);
        }
        return Current > 0 ? Current - 1 : Tracks.Count - 1;
    }

    private void EnsureShuffle()
    {
        if (_shuffleOrder.Count != Tracks.Count || !_shuffleOrder.Contains(Current)) Reshuffle(-1);
    }

    private void Reshuffle(int avoidFirst)
    {
        var order = Enumerable.Range(0, Tracks.Count).ToList();
        for (var i = order.Count - 1; i > 0; i--)
        {
            var j = _rng.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        if (avoidFirst >= 0 && order.Count > 1 && order[0] == avoidFirst)
        {
            (order[0], order[1]) = (order[1], order[0]);
        }
        // When starting a pass mid-playlist, put the current track first so "next" moves forward.
        if (avoidFirst < 0 && Current >= 0)
        {
            order.Remove(Current);
            order.Insert(0, Current);
        }
        _shuffleOrder = order;
    }

    /// <summary>"Artist - Title" style display name from the file name.</summary>
    public static string DisplayName(string path) => Path.GetFileNameWithoutExtension(path).Replace('_', ' ');
}
