using System.Runtime.InteropServices;
using System.Windows.Input;
using System.Windows.Interop;

namespace Remy;

/// <summary>Rules for shortcuts written like "Ctrl+Alt+R".</summary>
public static class Shortcut
{
    public static KeyGesture? Parse(string text)
    {
        try
        {
            return new KeyGestureConverter().ConvertFromInvariantString(text) is KeyGesture { Key: not Key.None } keys ? keys : null;
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException) { return null; }
    }

    /// <summary>Says why this cannot be a shortcut, or null when it can.</summary>
    public static string? Problem(string text)
    {
        if (Parse(text) is not { } keys) return $"\"{text}\" is not a shortcut. Try something like Ctrl+Alt+R.";
        if (keys.Modifiers.HasFlag(ModifierKeys.Windows)) return "Windows keeps shortcuts with the Windows key for itself. Please choose another.";
        if (keys.Key == Key.F12) return "Windows reserves F12. Please choose another key.";
        // One alone would take keys like Ctrl+C or Alt+F4 away from every app.
        return keys.Modifiers is ModifierKeys.None or ModifierKeys.Control or ModifierKeys.Alt or ModifierKeys.Shift
            ? $"{text} could get in the way of other apps. Use at least two of Ctrl, Alt and Shift." : null;
    }

    public static bool Same(string a, string b) =>
        Parse(a) is { } x && Parse(b) is { } y && (x.Key, x.Modifiers) == (y.Key, y.Modifiers);
}

/// <summary>Shortcuts that work in every app. Each action goes with the shortcut in the same place.</summary>
public sealed class Hotkeys : IDisposable
{
    readonly HwndSource _window = new(new HwndSourceParameters("Remy shortcuts") { ParentWindow = MessageOnly, WindowStyle = 0 });
    readonly Action[] _actions;

    public Hotkeys(params Action[] actions)
    {
        _actions = actions;
        _window.AddHook(OnMessage);
    }

    /// <summary>Replaces all shortcuts; an empty one is off. Says which could not be used, or null.</summary>
    public string? Set(params string[] shortcuts)
    {
        string? problem = null;
        // All of them first, so that two can be swapped.
        for (int i = 0; i < _actions.Length; i++) UnregisterHotKey(_window.Handle, i);
        for (int i = 0; i < _actions.Length; i++)
        {
            if (Shortcut.Parse(shortcuts[i]) is not { } keys) continue;
            // WPF's modifier values are the ones Windows uses.
            if (RegisterHotKey(_window.Handle, i, (uint)keys.Modifiers | NoRepeat, (uint)KeyInterop.VirtualKeyFromKey(keys.Key))) continue;
            int error = Marshal.GetLastWin32Error();
            problem ??= error == AlreadyRegistered
                ? $"Another app already uses {shortcuts[i]}. Please choose a different shortcut."
                : $"Windows did not accept {shortcuts[i]}. {Marshal.GetPInvokeErrorMessage(error)}";
        }
        return problem;
    }

    IntPtr OnMessage(IntPtr window, int message, IntPtr id, IntPtr keys, ref bool handled)
    {
        if (message == HotkeyPressed) _actions[id]();
        return 0;
    }

    // Closing the window also frees its shortcuts.
    public void Dispose() => _window.Dispose();

    static readonly IntPtr MessageOnly = -3;
    const int HotkeyPressed = 0x0312, AlreadyRegistered = 1409;
    const uint NoRepeat = 0x4000;

    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);
}
