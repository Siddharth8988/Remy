using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace Remy;

/// <param name="SinceInput">Time since any key press or mouse movement.</param>
/// <param name="Cpu">Whole-machine use since the last reading, 0 to 1.</param>
/// <param name="KeepAway">A full-screen app is on Remy's screen, a presentation is running, or the PC is locked.</param>
public readonly record struct Signals(TimeSpan SinceInput, double Cpu, bool KeepAway);

/// <summary>Reads cheap system counters. It never sees which keys were pressed or what is on screen.</summary>
public sealed class SignalReader
{
    long _idle, _total;

    public SignalReader() => ReadCpu();

    /// <param name="screen">Full bounds of the screen Remy is on.</param>
    public Signals Read(Rectangle screen) => new(SinceInput(), ReadCpu(), ShouldKeepAway() || IsCovered(screen));

    static TimeSpan SinceInput()
    {
        var info = new LastInput { Size = (uint)Marshal.SizeOf<LastInput>() };
        if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
        // Both counters wrap after 49 days; unsigned subtraction stays correct across that.
        return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
    }

    double ReadCpu()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return 0;
        // Windows counts idle time inside kernel time.
        long total = kernel + user, passed = total - _total, rested = idle - _idle;
        (_idle, _total) = (idle, total);
        return passed <= 0 ? 0 : Math.Clamp(1 - (double)rested / passed, 0, 1);
    }

    static bool ShouldKeepAway() =>
        SHQueryUserNotificationState(out int state) == 0 && state is NotPresent or FullScreen3D or Presentation;

    // Windows also has a "busy" state for full-screen apps, but it only covers the main screen.
    const int NotPresent = 1, FullScreen3D = 3, Presentation = 4;

    /// <summary>True when the window in the middle of the screen fills all of it, taskbar included.</summary>
    static bool IsCovered(Rectangle screen)
    {
        var window = GetAncestor(WindowFromPoint(new NativePoint { X = screen.X + screen.Width / 2, Y = screen.Y + screen.Height / 2 }), RootWindow);
        if (window == IntPtr.Zero || !GetWindowRect(window, out var r)) return false;
        if (!Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom).Contains(screen)) return false;
        // With an auto-hiding taskbar, an ordinary maximised window fills the screen too.
        if (IsZoomed(window) && (GetWindowLong(window, Style) & Caption) == Caption) return false;
        var name = new StringBuilder(64);
        GetClassName(window, name, name.Capacity);
        return name.ToString() is not ("Progman" or "WorkerW"); // The desktop itself.
    }

    const uint RootWindow = 2;
    const int Style = -16, Caption = 0x00C00000;

    [StructLayout(LayoutKind.Sequential)]
    struct NativePoint { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    struct NativeRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    struct LastInput { public uint Size, Time; }

    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(NativePoint point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint which);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr window, StringBuilder name, int size);
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
}
