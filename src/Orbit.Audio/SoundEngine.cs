using System.Runtime.InteropServices;
using Orbit.Core.Models;

namespace Orbit.Audio;

/// <summary>
/// Low-latency UI sound player built on the Windows PlaySound API (SND_MEMORY | SND_ASYNC).
/// Design decisions:
///  * one voice: a new sound replaces the current one, so sounds never pile up;
///  * hover sounds never interrupt a more important sound and are rate-limited;
///  * clips are decoded once per collection and the gain is baked in (no runtime DSP);
///  * nothing plays continuously and no audio device is held open between sounds.
/// </summary>
public sealed partial class SoundEngine : IDisposable
{
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;
    private const uint SND_NOSTOP = 0x0010;

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(IntPtr pszSound, IntPtr hmod, uint fdwSound);

    private readonly string _soundsRoot;
    private readonly object _gate = new();
    private readonly Dictionary<string, WavClip> _clips = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, byte[]> _rendered = new(StringComparer.OrdinalIgnoreCase);
    private GCHandle _playing;
    private DateTime _busyUntil = DateTime.MinValue;
    private DateTime _lastHover = DateTime.MinValue;
    private SoundSettings _settings = new();
    private string _loadedCollection = string.Empty;
    private string? _loadedSignature;
    private bool _disposed;

    /// <summary>Set by Studio Silence, Safe Mode or full-screen detection: suppresses every sound.</summary>
    public bool Suppressed { get; set; }

    public SoundEngine(string soundsRoot) => _soundsRoot = soundsRoot;

    public void Apply(SoundSettings settings)
    {
        lock (_gate)
        {
            _settings = settings;
            _rendered.Clear();
            // Reload when the collection or the set of custom files changed (import, clear, undo).
            var signature = settings.Collection + "|" + string.Join("|", settings.CustomFiles.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase).Select(kv => kv.Key + "=" + kv.Value));
            if (!string.Equals(_loadedSignature, signature, StringComparison.OrdinalIgnoreCase))
            {
                LoadCollection(settings.Collection);
                _loadedSignature = signature;
            }
        }
    }

    private void LoadCollection(string collection)
    {
        _clips.Clear();
        var dir = Path.Combine(_soundsRoot, SoundEvents.Collections.Contains(collection) ? collection : "hybrid");
        foreach (var ev in SoundEvents.All)
        {
            var clip = WavClip.TryLoad(Path.Combine(dir, ev + ".wav"));
            if (clip is not null)
            {
                _clips[ev] = clip;
            }
        }
        foreach (var (ev, file) in _settings.CustomFiles)
        {
            var clip = WavClip.TryLoad(file);
            if (clip is not null)
            {
                _clips[ev] = clip;
            }
        }
        _loadedCollection = collection;
    }

    public void Play(string soundEvent) => Play(soundEvent, force: false);

    /// <summary>Plays a sound; <paramref name="force"/> ignores the per-event toggle (used for previews in Studio).</summary>
    public void Play(string soundEvent, bool force)
    {
        if (_disposed || (Suppressed && !force))
        {
            return;
        }
        lock (_gate)
        {
            var s = _settings;
            if (!force && (!s.Enabled || s.MasterVolume <= 0))
            {
                return;
            }
            var evSetting = s.Events.TryGetValue(soundEvent, out var es) ? es : null;
            if (!force && evSetting is { Enabled: false })
            {
                return;
            }
            var now = DateTime.UtcNow;
            var isHover = soundEvent == SoundEvents.Hover;
            if (isHover && !force)
            {
                if (!s.HoverEnabled || now - _lastHover < TimeSpan.FromMilliseconds(s.HoverMinIntervalMs) || now < _busyUntil)
                {
                    return;
                }
                _lastHover = now;
            }
            if (!_clips.TryGetValue(soundEvent, out var clip))
            {
                return;
            }
            var gain = Math.Clamp(s.MasterVolume * (evSetting?.Volume ?? 1.0), 0, 1);
            var key = soundEvent + "|" + gain.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
            if (!_rendered.TryGetValue(key, out var bytes))
            {
                bytes = clip.WithGain(gain);
                _rendered[key] = bytes;
            }

            // Keep the buffer pinned while Windows plays it asynchronously.
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            PlaySound(handle.AddrOfPinnedObject(), IntPtr.Zero, SND_ASYNC | SND_MEMORY | SND_NODEFAULT);
            if (_playing.IsAllocated)
            {
                _playing.Free(); // PlaySound has already stopped the previous sound.
            }
            _playing = handle;
            if (!isHover)
            {
                _busyUntil = now + clip.Duration;
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            PlaySound(IntPtr.Zero, IntPtr.Zero, 0);
            if (_playing.IsAllocated)
            {
                _playing.Free();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
    }
}
