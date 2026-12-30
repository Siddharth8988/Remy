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
    }

    public Rectangle Bounds
    {
        get
        {
            GetWindowRect(_handle, out var r);
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
    }

    public void MoveTo(Point p) => SetWindowPos(_handle, IntPtr.Zero, p.X, p.Y, 0, 0, NoSize | NoZOrder | NoActivatePos);

    /// <summary>Puts this just behind another app's window, which also ends floating above everything.</summary>
    public void PutBehind(IntPtr window) => SetWindowPos(_handle, window, 0, 0, 0, 0, NoSize | NoMove | NoActivatePos);

    public void PutOnTop() => SetWindowPos(_handle, AlwaysOnTop, 0, 0, 0, 0, NoSize | NoMove | NoActivatePos);

    static readonly IntPtr AlwaysOnTop = -1;
    const int ExStyle = -20;
    const int NoActivate = 0x08000000, ToolWindow = 0x80, PassThrough = 0x20;
    const uint NoSize = 0x1, NoMove = 0x2, NoZOrder = 0x4, NoActivatePos = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(IntPtr window, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern nint SetWindowLongPtr(IntPtr window, int index, nint value);
}
