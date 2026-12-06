using NAudio.Dsp;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using Orbit.Core.Music;

namespace Orbit.Audio;

/// <summary>
/// ORBIT Music playback: Media Foundation decoding (mp3, m4a/aac, wma, wav, flac), a 10-band equalizer with
/// preamp, balance and volume, and a tap that feeds the spectrum visualizer. One track at a time.
/// </summary>
public sealed class MusicEngine : IDisposable
{
    private readonly object _gate = new();
    private WaveOutEvent? _output;
    private MediaFoundationReader? _reader;
    private DspChain? _chain;
    private bool _stopRequested;
    private float _volume = 0.7f;
    private float _balance;
    private readonly double[] _gains = new double[Equalizer.Bands.Length];
    private double _preamp;
    private bool _eqEnabled;

    /// <summary>Raised on the UI thread when a track reaches its end on its own (not on Stop or Open).</summary>
    public event Action? TrackEnded;
    /// <summary>Raised when a file cannot be decoded or the device fails.</summary>
    public event Action<string>? Failed;

    public string? CurrentPath { get; private set; }
    public bool IsPlaying => _output?.PlaybackState == PlaybackState.Playing;
    public bool IsPaused => _output?.PlaybackState == PlaybackState.Paused;
    public TimeSpan Duration { get { lock (_gate) return _reader?.TotalTime ?? TimeSpan.Zero; } }
    public int SampleRate => _reader?.WaveFormat.SampleRate ?? 0;
    public int Channels => _reader?.WaveFormat.Channels ?? 0;
    public int Bitrate => _reader is null ? 0 : (int)(_reader.WaveFormat.AverageBytesPerSecond * 8 / 1000);

    public TimeSpan Position
    {
        get { lock (_gate) return _reader?.CurrentTime ?? TimeSpan.Zero; }
        set
        {
            lock (_gate)
            {
                if (_reader is null) return;
                var t = value < TimeSpan.Zero ? TimeSpan.Zero : value > _reader.TotalTime ? _reader.TotalTime : value;
                _reader.CurrentTime = t;
            }
        }
    }

    public double Volume
    {
        get => _volume;
        set { _volume = (float)Math.Clamp(value, 0, 1); if (_chain is not null) _chain.Volume = _volume; }
    }

    public double Balance
    {
        get => _balance;
        set { _balance = (float)Math.Clamp(value, -1, 1); if (_chain is not null) _chain.Balance = _balance; }
    }

    public void SetEqualizer(bool enabled, double preamp, IReadOnlyList<double> gains)
    {
        _eqEnabled = enabled;
        _preamp = Equalizer.Clamp(preamp);
        for (var i = 0; i < _gains.Length && i < gains.Count; i++) _gains[i] = Equalizer.Clamp(gains[i]);
        _chain?.Configure(_eqEnabled, _preamp, _gains);
    }

    /// <summary>Opens a file and starts playing it. Returns false (and raises <see cref="Failed"/>) if it cannot be played.</summary>
    public bool Play(string path)
    {
        CloseTrack();
        try
        {
            var reader = new MediaFoundationReader(path);
            var chain = new DspChain(reader.ToSampleProvider()) { Volume = _volume, Balance = _balance };
            chain.Configure(_eqEnabled, _preamp, _gains);
            var output = new WaveOutEvent { DesiredLatency = 200, NumberOfBuffers = 3 };
            output.Init(new SampleToWaveProvider16(chain));
            output.PlaybackStopped += OnStopped;
            lock (_gate)
            {
                _reader = reader;
                _chain = chain;
                _output = output;
            }
            CurrentPath = path;
            _stopRequested = false;
            output.Play();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException
                                       or ArgumentException or NotSupportedException or System.Runtime.InteropServices.COMException
                                       or NAudio.MmException)
        {
            CloseTrack();
            Failed?.Invoke(ex.Message);
            return false;
        }
    }

    public void Pause() => _output?.Pause();

    public void Resume() => _output?.Play();

    public void Stop()
    {
        if (_output is null) return;
        _stopRequested = true;
        _output.Stop();
        Position = TimeSpan.Zero;
    }

    /// <summary>Fills <paramref name="bands"/> with 0..1 levels on a log frequency scale (for the visualizer).</summary>
    public void GetSpectrum(float[] bands)
    {
        var chain = _chain;
        if (chain is null || !IsPlaying)
        {
            for (var i = 0; i < bands.Length; i++) bands[i] *= 0.82f;
            return;
        }
        chain.Spectrum(bands, chain.SampleRate);
    }

    private void OnStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null)
        {
            Failed?.Invoke(e.Exception.Message);
            return;
        }
        if (!_stopRequested && ReferenceEquals(sender, _output)) TrackEnded?.Invoke();
    }

    private void CloseTrack()
    {
        WaveOutEvent? output;
        MediaFoundationReader? reader;
        lock (_gate)
        {
            output = _output;
            reader = _reader;
            _output = null;
            _reader = null;
            _chain = null;
        }
        if (output is not null)
        {
            _stopRequested = true;
            output.PlaybackStopped -= OnStopped;
            output.Stop();
            output.Dispose();
        }
        reader?.Dispose();
        CurrentPath = null;
    }

    public void Dispose() => CloseTrack();

    /// <summary>Equalizer + preamp + balance + volume, with a mono tap for the FFT.</summary>
    private sealed class DspChain : ISampleProvider
    {
        private const int FftSize = 1024;
        private const int FftM = 10;
        private readonly ISampleProvider _source;
        private readonly int _channels;
        private BiQuadFilter[,]? _filters;
        private float _preampGain = 1f;
        private readonly float[] _ring = new float[FftSize];
        private int _ringPos;
        private readonly Complex[] _fft = new Complex[FftSize];

        public DspChain(ISampleProvider source)
        {
            _source = source;
            _channels = source.WaveFormat.Channels;
        }

        public WaveFormat WaveFormat => _source.WaveFormat;
        public int SampleRate => _source.WaveFormat.SampleRate;
        public float Volume { get; set; } = 1f;
        public float Balance { get; set; }

        public void Configure(bool enabled, double preampDb, double[] gains)
        {
            if (!enabled)
            {
                _filters = null;
                _preampGain = 1f;
                return;
            }
            var f = new BiQuadFilter[_channels, gains.Length];
            for (var c = 0; c < _channels; c++)
            {
                for (var b = 0; b < gains.Length; b++)
                {
                    var freq = Math.Min(Equalizer.Bands[b], SampleRate / 2.0 - 100);
                    f[c, b] = BiQuadFilter.PeakingEQ(SampleRate, (float)freq, 1.0f, (float)gains[b]);
                }
            }
            _filters = f;
            _preampGain = (float)Math.Pow(10, preampDb / 20);
        }

        public int Read(float[] buffer, int offset, int count)
        {
            var n = _source.Read(buffer, offset, count);
            var filters = _filters;
            var vol = Volume;
            var left = Balance > 0 ? 1 - Balance : 1f;
            var right = Balance < 0 ? 1 + Balance : 1f;
            for (var i = 0; i < n; i++)
            {
                var ch = i % _channels;
                var s = buffer[offset + i];
                if (filters is not null)
                {
                    s *= _preampGain;
                    for (var b = 0; b < filters.GetLength(1); b++) s = filters[ch, b].Transform(s);
                }
                if (_channels == 2) s *= ch == 0 ? left : right;
                s *= vol;
                buffer[offset + i] = s > 1f ? 1f : s < -1f ? -1f : s;
                if (ch == 0)
                {
                    _ring[_ringPos] = s;
                    _ringPos = (_ringPos + 1) % FftSize;
                }
            }
            return n;
        }

        public void Spectrum(float[] bands, int sampleRate)
        {
            for (var i = 0; i < FftSize; i++)
            {
                var w = (float)FastFourierTransform.HannWindow(i, FftSize);
                _fft[i].X = _ring[(_ringPos + i) % FftSize] * w;
                _fft[i].Y = 0;
            }
            FastFourierTransform.FFT(true, FftM, _fft);
            var nyquist = sampleRate / 2.0;
            for (var b = 0; b < bands.Length; b++)
            {
                // 40 Hz .. 16 kHz, logarithmic.
                var f0 = 40 * Math.Pow(16000 / 40.0, (double)b / bands.Length);
                var f1 = 40 * Math.Pow(16000 / 40.0, (double)(b + 1) / bands.Length);
                var i0 = Math.Clamp((int)(f0 / nyquist * (FftSize / 2)), 1, FftSize / 2 - 1);
                var i1 = Math.Clamp((int)(f1 / nyquist * (FftSize / 2)), i0 + 1, FftSize / 2);
                double peak = 0;
                for (var i = i0; i < i1; i++)
                {
                    var m = Math.Sqrt(_fft[i].X * _fft[i].X + _fft[i].Y * _fft[i].Y);
                    if (m > peak) peak = m;
                }
                var db = 20 * Math.Log10(peak + 1e-9);
                var level = (float)Math.Clamp((db + 60) / 60, 0, 1);
                bands[b] = level > bands[b] ? level : bands[b] * 0.82f + level * 0.18f;
            }
        }
    }
}
