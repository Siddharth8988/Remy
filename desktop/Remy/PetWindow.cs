using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace Remy;

/// <summary>The small window Remy lives in: shows the current frame, and can be dragged and dropped.</summary>
public sealed class PetWindow : OverlayWindow
{
    readonly Dictionary<Pose, ImageSource[]> _sprites = Sprites.Load(Path.Combine(AppContext.BaseDirectory, "Sprites"));
    readonly Animator _animator = new(WakeUp.Steps(DateTime.Now));
    readonly DispatcherTimer _frameTimer = new();
    readonly Image _image = new();
    readonly BubbleWindow _bubble = new();
    readonly FrameClock _motion;
    readonly Behaviour _behaviour;
    readonly SignalReader _signals = new();
    readonly DispatcherTimer _senses = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly DispatcherTimer _remarkTimer = new() { Interval = TimeSpan.FromSeconds(1.8) };
    readonly ScaleTransform _squash = new(1, 1);
    string? _remark;
    bool _keepAway, _dragged;
    int _clicks;
    const int ClickSlack = 5;
    double _y, _speed;
    Point _grab;

    public PetWindow()
    {
        Title = "Remy";
        _motion = new FrameClock(Dispatcher);
        _behaviour = new Behaviour(_animator, Random.Shared);
        // One art pixel per screen pixel at 150% scaling.
        Width = Sprites.CellWidth / 1.5;
        Height = Sprites.CellHeight / 1.5;
        // Squashes towards the feet when patted.
        _image.RenderTransformOrigin = new System.Windows.Point(0.5, 1);
        _image.RenderTransform = _squash;
        Content = _image;
        ShowFrame();
        _frameTimer.Tick += (_, _) => { _animator.Advance(); ShowFrame(); };
        // Runs while hidden too, to notice when a full-screen app closes.
        _senses.Tick += (_, _) => Sense();
        _senses.Start();
        _remarkTimer.Tick += (_, _) => Remark(null);
        _bubble.SizeChanged += (_, _) => PlaceBubble();
        _bubble.DpiChanged += (_, _) => Dispatcher.BeginInvoke(PlaceBubble);
        // Hiding pauses the animation where it is; showing carries on from there.
        IsVisibleChanged += (_, _) =>
        {
            _frameTimer.IsEnabled = IsVisible;
            Log?.Invoke(IsVisible ? "shown" : "hidden");
            if (IsVisible) { ShowFrame(); return; }
            Remark(null);
            _bubble.Dismiss();
        };
    }

    /// <summary>Diagnostics: called with each new pose.</summary>
    public Action<string>? Log { get; set; }
    Pose? _logged;

    void ShowFrame()
    {
        if (Log is not null && _logged != _animator.Pose)
        {
            _logged = _animator.Pose;
            Log($"{_logged} active={_behaviour.IsActive} busy={_behaviour.IsBusy}");
        }
        _image.Source = _sprites[_animator.Pose][_animator.Frame];
        _frameTimer.Interval = TimeSpan.FromMilliseconds(_animator.FrameMs);
        ShowBubble();
    }

    void ShowBubble()
    {
        if (!IsVisible) return;
        _bubble.Say(_remark ?? _animator.Bubble);
        PlaceBubble();
    }

    /// <summary>Says something briefly without changing what Remy is doing.</summary>
    void Remark(string? text)
    {
        _remarkTimer.Stop();
        _remark = text;
        if (text is not null) _remarkTimer.Start();
        ShowBubble();
    }

    void Sense()
    {
        var signals = _signals.Read(Forms.Screen.FromRectangle(Bounds).Bounds);
        if (signals.KeepAway != _keepAway)
        {
            _keepAway = signals.KeepAway;
            UpdateVisible();
        }
        if (IsVisible && _behaviour.Update(TimeSpan.FromMilliseconds(Environment.TickCount64), signals)) ShowFrame();
    }

    void Click(int count)
    {
        var pose = _animator.Pose;
        if (_behaviour.Click(count) is { } reply)
        {
            Remark(reply);
            var squash = new DoubleAnimation(0.92, TimeSpan.FromMilliseconds(90)) { AutoReverse = true };
            _squash.BeginAnimation(ScaleTransform.ScaleYProperty, squash);
        }
        if (_animator.Pose == pose) return;
        // Waking ends any sleepy mumbling.
        if (pose == Pose.Sleep) Remark(null);
        ShowFrame();
    }

    void PlaceBubble()
    {
        if (_bubble.IsVisible) _bubble.MoveTo(Motion.BubbleSpot(Bounds, _bubble.Bounds.Size, Area));
    }

    void MovePet(Point p)
    {
        MoveTo(p);
        PlaceBubble();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var area = Forms.Screen.PrimaryScreen!.WorkingArea;
        MoveTo(Motion.KeepInside(Bounds with { X = area.Right, Y = area.Bottom }, area));
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        // A static event would otherwise keep the window alive.
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _motion.Stop();
        _frameTimer.Stop();
        _senses.Stop();
        _remarkTimer.Stop();
        _bubble.Close();
        base.OnClosed(e);
    }

    void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(Settle);

    Rectangle Area => Forms.Screen.FromRectangle(Bounds).WorkingArea;

    // Dragging

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _motion.Stop();
        var cursor = Forms.Cursor.Position;
        var pet = Bounds;
        _grab = new Point(cursor.X - pet.X, cursor.Y - pet.Y);
        _dragged = false;
        _clicks = e.ClickCount;
        CaptureMouse();
    }

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        var cursor = Forms.Cursor.Position;
        var pet = Bounds;
        var wanted = pet with { X = cursor.X - _grab.X, Y = cursor.Y - _grab.Y };
        // A slightly shaky click is still a click.
        _dragged |= Math.Abs(wanted.X - pet.X) > ClickSlack || Math.Abs(wanted.Y - pet.Y) > ClickSlack;
        if (!_dragged) return;
        MovePet(Motion.KeepInside(wanted, Forms.Screen.FromPoint(cursor).WorkingArea));
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        bool click = IsMouseCaptured && !_dragged;
        ReleaseMouseCapture();
        if (click) Click(_clicks);
    }

    // Also reached when Windows takes the mouse away mid-drag.
    protected override void OnLostMouseCapture(System.Windows.Input.MouseEventArgs e) => Settle();

    // Falling

    void Settle()
    {
        MovePet(Motion.KeepInside(Bounds, Area));
        if (_motion.IsRunning || !IsVisible) return;
        _y = Bounds.Y;
        _speed = 0;
        _motion.Start(Fall);
    }

    void Fall(double seconds)
    {
        var pet = Bounds;
        double floor = Area.Bottom - pet.Height;
        (_y, _speed) = Motion.Fall(_y, _speed, seconds, floor);
        MovePet(new Point(pet.X, (int)Math.Round(_y)));
        if (_y >= floor) _motion.Stop();
    }

    /// <summary>What the user chose. Remy can also be away for a full-screen app.</summary>
    public bool HiddenByUser { get; private set; }

    public void ToggleVisible()
    {
        HiddenByUser = !HiddenByUser;
        UpdateVisible();
    }

    void UpdateVisible()
    {
        bool show = !HiddenByUser && !_keepAway;
        if (show == IsVisible) return;
        if (!show)
        {
            _motion.Stop();
            Hide();
        }
        else
        {
            Show();
            Settle();
        }
    }

    /// <summary>Walks along the floor, then rests, and writes the measured cost to a file.</summary>
    public async Task MeasureAsync(string file)
    {
        await Task.Delay(2000);
        var area = Area;
        double x = area.Left, direction = 1;
        int updates = 0;
        var worst = TimeSpan.Zero;
        var clock = Stopwatch.StartNew();
        var previous = TimeSpan.Zero;

        void Walk(double seconds)
        {
            var pet = Bounds;
            x += direction * 240 * seconds;
            if (x <= area.Left) direction = 1;
            if (x >= area.Right - pet.Width) direction = -1;
            MovePet(new Point((int)Math.Round(x), pet.Y));
            updates++;
            if (updates > 1 && clock.Elapsed - previous > worst) worst = clock.Elapsed - previous;
            previous = clock.Elapsed;
        }

        async Task<double> CpuPercent(int milliseconds)
        {
            using var me = Process.GetCurrentProcess();
            var before = me.TotalProcessorTime;
            var timer = Stopwatch.StartNew();
            await Task.Delay(milliseconds);
            me.Refresh();
            return 100 * (me.TotalProcessorTime - before) / timer.Elapsed / Environment.ProcessorCount;
        }

        _motion.Start(Walk);
        clock.Restart();
        double moving = await CpuPercent(8000);
        double rate = updates / clock.Elapsed.TotalSeconds;
        _motion.Stop();
        await Task.Delay(500);
        double still = await CpuPercent(5000);

        using var process = Process.GetCurrentProcess();
        File.WriteAllText(file, FormattableString.Invariant(
            $"updates/s {rate:F1}; longest gap {worst.TotalMilliseconds:F0} ms; CPU moving {moving:F2}%, still {still:F2}%; memory {process.WorkingSet64 >> 20} MB working set, {process.PrivateMemorySize64 >> 20} MB private; window {Bounds}; area {area}"));
    }
}
