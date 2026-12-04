using System.Windows.Input;
using System.Windows.Interop;
using Orbit.Core.Services;

namespace Orbit.Windows;

public sealed record HotkeyRegistration(string Name, string Gesture, bool Success);

/// <summary>Global hotkeys through RegisterHotKey (no keyboard hooks). Failed registrations are reported, never forced.</summary>
public sealed class HotkeyManager : IDisposable
{
    private readonly HwndSource _source;
    private readonly Dictionary<int, Action> _actions = [];
    private int _nextId = 0x4B00;

    public HotkeyManager()
    {
        var p = new HwndSourceParameters("KB-ORBIT-Hotkeys") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = new IntPtr(-3) /* HWND_MESSAGE */ };
        _source = new HwndSource(p);
        _source.AddHook(WndProc);
    }

    public HotkeyRegistration Register(string name, string gesture, Action action)
    {
        if (!HotkeyParser.TryParse(gesture, out var g))
        {
            return new(name, gesture, false);
        }
        uint mods = 0x4000; // MOD_NOREPEAT
        if (g.Modifiers.HasFlag(HotkeyModifiers.Alt)) mods |= 0x1;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Ctrl)) mods |= 0x2;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Shift)) mods |= 0x4;
        if (g.Modifiers.HasFlag(HotkeyModifiers.Win)) mods |= 0x8;
        Key key;
        try
        {
            key = (Key)new KeyConverter().ConvertFromInvariantString(g.Key)!;
        }
        catch (Exception)
        {
            return new(name, gesture, false);
        }
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        var id = _nextId++;
        if (!Native.RegisterHotKey(_source.Handle, id, mods, vk))
        {
            return new(name, gesture, false);
        }
        _actions[id] = action;
        return new(name, gesture, true);
    }

    public void UnregisterAll()
    {
        foreach (var id in _actions.Keys)
        {
            Native.UnregisterHotKey(_source.Handle, id);
        }
        _actions.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && _actions.TryGetValue(wParam.ToInt32(), out var a))
        {
            handled = true;
            a();
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.Dispose();
    }
}
