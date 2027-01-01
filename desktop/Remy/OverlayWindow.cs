using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace Remy;

/// <summary>
/// A transparent window that floats above others and never takes focus. Windows passes clicks
/// on fully transparent pixels to the app below, so nothing may paint a background.
/// Positions are physical pixels, because monitors can have different scaling.
/// </summary>
public abstract class OverlayWindow : Window
{
    IntPtr _handle;
    // WPF activates a window when it reaches a monitor with other scaling, which would take the keyboard from
    // the chat. Windows asks this first, for windows of Remy's own thread only. The data starts with whether a click
    // is the reason; refusing that would swallow the click, and Remy could not be picked up.
    static readonly HashSet<IntPtr> NeverActive = [];
    static readonly HookProc Refuse = (code, window, data) => code == AboutToActivate && NeverActive.Contains(window) && Marshal.ReadInt32(data) == 0 ? 1 : CallNextHookEx(0, code, window, data);

    protected OverlayWindow()
    {
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
    }

    /// <summary>True when every click should pass through, even on painted pixels.</summary>
    protected virtual bool IgnoresMouse => false;

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _handle = new WindowInteropHelper(this).Handle;
        nint style = GetWindowLongPtr(_handle, ExStyle) | NoActivate | ToolWindow;
        if (IgnoresMouse) style |= PassThrough;
        SetWindowLongPtr(_handle, ExStyle, style);
        if (NeverActive.Count == 0) SetWindowsHookEx(ActivationHook, Refuse, 0, GetCurrentThreadId());
        NeverActive.Add(_handle);
    }

    public Rectangle Bounds => BoundsOf(_handle);

    public void MoveTo(Point p) => Move(_handle, p);

    internal static Rectangle BoundsOf(IntPtr window)
    {
        GetWindowRect(window, out var r);
        return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
    }

    internal static void Move(IntPtr window, Point p) => SetWindowPos(window, IntPtr.Zero, p.X, p.Y, 0, 0, NoSize | NoZOrder | NoActivatePos);

    /// <summary>Above other windows that also stay on top, such as the taskbar.</summary>
    public void PutOnTop() => SetWindowPos(_handle, AlwaysOnTop, 0, 0, 0, 0, NoSize | NoMove | NoActivatePos);

    static readonly IntPtr AlwaysOnTop = -1;
    const int ExStyle = -20, ActivationHook = 5, AboutToActivate = 5;
    const int NoActivate = 0x08000000, ToolWindow = 0x80, PassThrough = 0x20;
    const uint NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoActivatePos = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }

    delegate nint HookProc(int code, IntPtr window, nint data);

    [DllImport("user32.dll", EntryPoint = "SetWindowsHookExW")] static extern IntPtr SetWindowsHookEx(int what, HookProc callback, IntPtr module, uint thread);
    [DllImport("user32.dll")] static extern nint CallNextHookEx(IntPtr hook, int code, IntPtr window, nint data);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(IntPtr window, int index, nint value);
}
