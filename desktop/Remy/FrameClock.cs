using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Remy;

/// <summary>
/// Calls back once per desktop refresh while running. WPF's own per-frame event is not used
/// because it stalls whenever a new sprite is drawn, which made movement stutter.
/// </summary>
sealed class FrameClock(Dispatcher dispatcher)
{
    int _run;

    public bool IsRunning { get; private set; }

    /// <param name="tick">Runs on the UI thread with the seconds since the last call.</param>
    public void Start(Action<double> tick)
    {
        Stop();
        IsRunning = true;
        int run = _run;
        new Thread(() =>
        {
            long last = Stopwatch.GetTimestamp();
            while (Volatile.Read(ref _run) == run)
            {
                // Fails when the desktop is not being composed, such as during a display change.
                if (DwmFlush() != 0) Thread.Sleep(16);
                try
                {
                    dispatcher.Invoke(() =>
                    {
                        // Stopped, or restarted, while this call was waiting.
                        if (_run != run) return;
                        long now = Stopwatch.GetTimestamp();
                        double seconds = Stopwatch.GetElapsedTime(last, now).TotalSeconds;
                        last = now;
                        tick(seconds);
                    }, DispatcherPriority.Send);
                }
                catch (TaskCanceledException)
                {
                    return; // The app is closing.
                }
            }
        }) { IsBackground = true, Name = "Frame clock" }.Start();
    }

    public void Stop()
    {
        Interlocked.Increment(ref _run);
        IsRunning = false;
    }

    [DllImport("dwmapi.dll")] static extern int DwmFlush();
}
