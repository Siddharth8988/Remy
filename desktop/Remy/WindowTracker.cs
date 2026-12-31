using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Remy;

/// <summary>Lists the app windows on the desktop and says when they change. It reads positions only, never titles or content.</summary>
public sealed class WindowTracker : IDisposable
{
    readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
    readonly Action _changed;
    readonly WinEvent _callback; // Windows holds only a raw pointer, so this must stay alive.
    readonly IntPtr[] _hooks;
    bool _waiting;

    /// <param name="changed">Called on this thread, once for a burst of changes.</param>
    public WindowTracker(Action changed)
    {
        _changed = changed;
        _callback = OnEvent;
        _hooks = [.. new (uint First, uint Last)[] { (Foreground, Foreground), (MinimizeStart, MinimizeEnd), (Destroy, Reorder), (LocationChange, LocationChange), (Cloaked, Uncloaked) }
            .Select(r => SetWinEventHook(r.First, r.Last, IntPtr.Zero, _callback, 0, 0, SkipOwnProcess))];
    }

    public void Dispose()
    {
        foreach (var hook in _hooks) UnhookWinEvent(hook);
    }

    void OnEvent(IntPtr hook, uint what, IntPtr window, int part, int child, uint thread, uint time)
    {
        // Part 0 is the window itself. The mouse pointer and controls inside windows also report moves.
        if (_waiting || window == IntPtr.Zero || part != 0 || child != 0) return;
        if (what == LocationChange && GetAncestor(window, Root) != window) return;
        _waiting = true;
        _dispatcher.BeginInvoke(DispatcherPriority.Input, () => { _waiting = false; _changed(); });
    }

    /// <summary>The window the user works in.</summary>
    public static IntPtr Working() => GetForegroundWindow();

    /// <summary>Visible app windows, front to back.</summary>
    public static List<AppWindow> Read()
    {
        var found = new List<AppWindow>();
        EnumWindows((window, _) =>
        {
            if (!IsWindowVisible(window) || IsIconic(window)) return true;
            // Framed windows only: this leaves out the desktop, taskbar, menus, tooltips and overlays such as Remy.
            int style = GetWindowLong(window, Style), extra = GetWindowLong(window, ExStyle);
            if (((style & Caption) != Caption && (style & ThickFrame) == 0) || (extra & (ToolWindow | PassThrough)) != 0) return true;
            // Cloaked: on another virtual desktop, or a suspended store app.
            if (DwmGetWindowAttribute(window, IsCloaked, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return true;
            if (DwmGetWindowAttribute(window, FrameBounds, out NativeRect r, Marshal.SizeOf<NativeRect>()) != 0) return true;
            if (r.Right > r.Left && r.Bottom > r.Top) found.Add(new(window, Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom)));
            return true;
        }, 0);
        return found;
    }

    const uint Foreground = 0x3, MinimizeStart = 0x16, MinimizeEnd = 0x17, Destroy = 0x8001, Reorder = 0x8004,
        LocationChange = 0x800B, Cloaked = 0x8017, Uncloaked = 0x8018;
    const uint SkipOwnProcess = 2, Root = 2;
    const int Style = -16, ExStyle = -20, Caption = 0x00C00000, ThickFrame = 0x00040000, ToolWindow = 0x80, PassThrough = 0x20;
    const int FrameBounds = 9, IsCloaked = 14;

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }

    delegate void WinEvent(IntPtr hook, uint what, IntPtr window, int part, int child, uint thread, uint time);
    delegate bool EnumProc(IntPtr window, nint data);

    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, nint data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint which);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int what, out int value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int what, out NativeRect value, int size);
}
