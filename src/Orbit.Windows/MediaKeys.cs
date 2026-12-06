using System.Windows;
using System.Windows.Interop;

namespace Orbit.Windows;

public enum MediaKey { PlayPause, Next, Previous, Stop }

/// <summary>
/// Keyboard media keys through RegisterHotKey on a window ORBIT owns (no hooks). If another player already
/// owns a key the registration fails quietly and that key keeps working for the other player.
/// </summary>
public sealed class MediaKeys : IDisposable
{
    private const int BaseId = 0x7100;
    private static readonly (MediaKey Key, uint Vk)[] Map =
        [(MediaKey.PlayPause, 0xB3), (MediaKey.Next, 0xB0), (MediaKey.Previous, 0xB1), (MediaKey.Stop, 0xB2)];

    private readonly HwndSource _source;
    private readonly Action<MediaKey> _handler;
    private readonly List<int> _ids = [];

    public MediaKeys(Window window, Action<MediaKey> handler)
    {
        _handler = handler;
        var h = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(h) ?? throw new InvalidOperationException("no window source");
        _source.AddHook(Hook);
        for (var i = 0; i < Map.Length; i++)
        {
            if (Native.RegisterHotKey(h, BaseId + i, 0x4000 /* MOD_NOREPEAT */, Map[i].Vk)) _ids.Add(BaseId + i);
        }
    }

    public int Registered => _ids.Count;

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (_ids.Contains(id))
            {
                _handler(Map[id - BaseId].Key);
                handled = true;
            }
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        foreach (var id in _ids) Native.UnregisterHotKey(_source.Handle, id);
        _ids.Clear();
        _source.RemoveHook(Hook);
    }
}
