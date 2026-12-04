using System.Buffers.Binary;
using Orbit.Core.Security;

namespace Orbit.Audio;

/// <summary>A PCM clip kept in memory as a complete RIFF file, ready for PlaySound(SND_MEMORY).</summary>
public sealed class WavClip
{
    private readonly byte[] _riff;
    private readonly int _dataOffset;
    private readonly int _dataLength;
    private readonly int _bits;

    public TimeSpan Duration { get; }

    private WavClip(byte[] riff, int dataOffset, int dataLength, int bits, TimeSpan duration)
    {
        _riff = riff;
        _dataOffset = dataOffset;
        _dataLength = dataLength;
        _bits = bits;
        Duration = duration;
    }

    public static WavClip? TryLoad(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > SafeImport.MaxWavBytes)
            {
                return null;
            }
            return TryParse(File.ReadAllBytes(path));
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static WavClip? TryParse(byte[] bytes)
    {
        if (!SafeImport.LooksLikePcmWav(bytes))
        {
            return null;
        }
        int pos = 12, channels = 1, rate = 44100, bits = 16, dataOff = -1, dataLen = 0;
        while (pos + 8 <= bytes.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(bytes, pos, 4);
            var size = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(pos + 4));
            if (size < 0) return null;
            if (id == "fmt ")
            {
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pos + 10));
                rate = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(pos + 12));
                bits = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(pos + 22));
            }
            else if (id == "data")
            {
                dataOff = pos + 8;
                dataLen = Math.Min(size, bytes.Length - dataOff);
                break;
            }
            pos += 8 + size + (size & 1);
        }
        if (dataOff < 0 || rate <= 0 || channels <= 0)
        {
            return null;
        }
        var seconds = dataLen / (double)(rate * channels * (bits / 8));
        return new WavClip(bytes, dataOff, dataLen, bits, TimeSpan.FromSeconds(seconds));
    }

    /// <summary>Returns a copy with samples scaled by <paramref name="gain"/> (0–1). Only 16-bit is scaled; others play at unity.</summary>
    public byte[] WithGain(double gain)
    {
        var copy = (byte[])_riff.Clone();
        if (_bits != 16 || gain >= 0.999)
        {
            return copy;
        }
        var span = copy.AsSpan(_dataOffset, _dataLength - (_dataLength % 2));
        for (var i = 0; i < span.Length; i += 2)
        {
            var s = BinaryPrimitives.ReadInt16LittleEndian(span[i..]);
            BinaryPrimitives.WriteInt16LittleEndian(span[i..], (short)Math.Round(s * gain));
        }
        return copy;
    }
}
