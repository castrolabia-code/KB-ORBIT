using Orbit.Core.Music;

namespace Orbit.UnitTests;

public class MusicTests
{
    private static PlaylistNavigator Nav(int n, int current = 0, int seed = 7)
    {
        var p = new PlaylistNavigator(seed);
        p.Load(Enumerable.Range(0, n).Select(i => $"C:\\m\\{i}.mp3"), current);
        return p;
    }

    [Fact]
    public void Sequential_next_wraps_with_repeat_all_and_stops_with_repeat_off()
    {
        var p = Nav(3, 2);
        p.Repeat = RepeatMode.All;
        Assert.Equal(0, p.Next(auto: true));
        p.Repeat = RepeatMode.Off;
        Assert.Equal(-1, p.Next(auto: true));
        Assert.Equal(0, p.Next(auto: false));
    }

    [Fact]
    public void Repeat_one_replays_only_on_auto_advance()
    {
        var p = Nav(3, 1);
        p.Repeat = RepeatMode.One;
        Assert.Equal(1, p.Next(auto: true));
        Assert.Equal(2, p.Next(auto: false));
    }

    [Fact]
    public void Shuffle_visits_every_track_once_per_pass()
    {
        var p = Nav(8, 0);
        p.Shuffle = true;
        p.Repeat = RepeatMode.Off;
        var seen = new HashSet<int> { p.Current };
        while (true)
        {
            var n = p.Next(auto: true);
            if (n < 0) break;
            Assert.True(seen.Add(n), "a track repeated within one shuffle pass");
            p.Current = n;
        }
        Assert.Equal(8, seen.Count);
    }

    [Fact]
    public void Previous_in_shuffle_returns_the_track_played_before()
    {
        var p = Nav(6, 2);
        p.Shuffle = true;
        var n = p.Next(auto: false);
        p.Current = n;
        Assert.Equal(2, p.Previous());
    }

    [Fact]
    public void Remove_and_move_keep_the_current_track()
    {
        var p = Nav(5, 3);
        var current = p.CurrentTrack;
        p.RemoveAt(0);
        Assert.Equal(current, p.CurrentTrack);
        p.Move(p.Current, 0);
        Assert.Equal(current, p.CurrentTrack);
        p.Move(3, 1);
        Assert.Equal(current, p.CurrentTrack);
    }

    [Fact]
    public void Add_skips_duplicates_case_insensitively()
    {
        var p = Nav(2);
        Assert.Equal(1, p.Add(["C:\\M\\0.MP3", "C:\\m\\new.flac"]));
        Assert.Equal(3, p.Tracks.Count);
    }

    [Fact]
    public void M3u_parses_relative_and_absolute_entries_and_skips_streams_and_non_audio()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "orbit-m3u");
        var text = "#EXTM3U\n#EXTINF:123,Artist - Song\nsongs/a.mp3\r\n" + Path.Combine(baseDir, "b.flac") + "\nhttp://radio/stream.mp3\nnotes.txt\n";
        var list = M3u.Parse(text, baseDir);
        Assert.Equal(2, list.Count);
        Assert.Equal(Path.GetFullPath(Path.Combine(baseDir, "songs/a.mp3")), list[0]);
        Assert.StartsWith("#EXTM3U", M3u.Write(list), StringComparison.Ordinal);
    }

    [Fact]
    public void Equalizer_presets_have_one_gain_per_band_within_limits()
    {
        foreach (var (_, gains) in Equalizer.Presets)
        {
            Assert.Equal(Equalizer.Bands.Length, gains.Length);
            Assert.All(gains, g => Assert.InRange(g, -Equalizer.MaxGain, Equalizer.MaxGain));
        }
        Assert.Equal(Equalizer.Bands.Length, new MusicSettings().EqualizerGains.Length);
    }
}

public class MediaFilesTests
{
    [Theory]
    [InlineData(@"C:\v\loop.MP4", true)]
    [InlineData(@"C:\v\clip.webm", true)]
    [InlineData(@"C:\v\photo.jpg", false)]
    [InlineData(null, false)]
    public void Video_detection_is_by_extension(string? path, bool video) => Assert.Equal(video, Orbit.Core.Media.MediaFiles.IsVideo(path));
}
