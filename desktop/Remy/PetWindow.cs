using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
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
    // Time to wave goodbye before hiding.
    readonly DispatcherTimer _leaving = new() { Interval = TimeSpan.FromSeconds(1.4) };
    bool _entering;
    readonly ScaleTransform _squash = new(1, 1);
    string? _remark;
    // The conversation: the pose to hold and the words in the bubble, until the timer ends them.
    readonly DispatcherTimer _talkTimer = new();
    Pose? _talking;
    string? _words;
    bool _keepAway, _dragged, _movedAsleep;
    int _clicks;
    const int ClickSlack = 5;
    double _grabX, _grabY, _cursorX, _swing, _swingSpeed;
    readonly RotateTransform _dangle = new();
    readonly Image _eyes = new();
    // Remy without the part behind a window, and the paws that hold on to that window's edge.
    readonly Grid _stage = new();
    readonly Image[] _paws = [new(), new()];
    // Cut from the art: a raised paw, and the pebble in the air. Both in art pixels.
    static readonly Int32Rect PawArt = new(158, 5, 26, 24), PebbleArt = new(15, 10, 32, 30);
    readonly TranslateTransform _gaze = new();
    readonly (ImageSource[] Blank, ImageSource[] Features)? _face = Sprites.LoadFace(Path.Combine(AppContext.BaseDirectory, "Sprites"));
    readonly DispatcherTimer _watch = new() { Interval = Far };
    static readonly TimeSpan Near = TimeSpan.FromMilliseconds(40), Far = TimeSpan.FromMilliseconds(200);
    static readonly TimeSpan ChaseTime = TimeSpan.FromSeconds(5);
    const int TapFrame = 3, StartledFrame = 4; // In the touch art.
    bool _cursorNear;
    long _chaseUntil;
    double _chaseFrom;
    /// <summary>Where the mouse pointer is. The live test pretends.</summary>
    public Func<Point> Pointer { get; set; } = () => Forms.Cursor.Position;
    readonly Body _body = new();
    /// <summary>For the live test.</summary>
    public Body Body => _body;
    public Pose Showing => _animator.Pose;
    public int ShowingFrame => _animator.Frame;
    /// <summary>For the live test: plays this now.</summary>
    public void Act(params Step[] steps)
    {
        _animator.Play(steps);
        ShowFrame();
    }
    readonly WindowTracker _windows;
    Pose? _travel;
    int _inTheWay;
    // The art leaves this much of the cell empty: under the feet, and above a lying Remy.
    const double FeetGap = 4.0 / Sprites.CellHeight, LyingGap = 90.0 / Sprites.CellHeight;
    // Where the cursor holds Remy when it is picked up.
    const double GripY = 10.0 / Sprites.CellHeight;
    // How far the legs hang over the edge in the sitting art. The arm that pats an icon gets the same room.
    const double LegDrop = 38.0 / Sprites.CellHeight;
    IReadOnlyList<Rectangle> _icons = [];
    long _iconsAt = -IconsAge;
    const int IconsAge = 30_000;

    public PetWindow()
    {
        Title = "Remy";
        _motion = new FrameClock(Dispatcher);
        _behaviour = new Behaviour(_animator, Random.Shared);
        _windows = new WindowTracker(() => { if (_body.Ground != IntPtr.Zero || _body.IsMoving) Look(); });
        // One art pixel per screen pixel at 150% scaling.
        Width = Sprites.WideCell / 1.5;
        Height = Sprites.CellHeight / 1.5;
        // Squashes towards the feet when patted.
        var layers = new Grid
        {
            RenderTransformOrigin = new System.Windows.Point(0.5, 1),
            RenderTransform = new TransformGroup { Children = { _squash, _dangle } },
            Children = { _image, _eyes },
        };
        _eyes.RenderTransform = _gaze;
        _stage.Children.Add(layers);
        var root = new Grid { Children = { _stage } };
        foreach (var paw in _paws)
        {
            paw.Source = Part(Pose.Hang, 1, PawArt);
            Pin(paw, PawArt);
            paw.Visibility = Visibility.Hidden;
            root.Children.Add(paw);
        }
        Content = root;
        ShowFrame();
        _frameTimer.Tick += (_, _) =>
        {
            _animator.Advance();
            if (_movedAsleep && _animator.Pose is not (Pose.Sleep or Pose.Wake))
            {
                _movedAsleep = false;
                if (_body.Ground != IntPtr.Zero && !_body.IsMoving && !IsHeld) _behaviour.FindItselfHigh();
            }
            KeepTalking();
            ShowFrame();
        };
        // Runs while hidden too, to notice when a full-screen app closes.
        _senses.Tick += (_, _) => Sense();
        _senses.Start();
        _remarkTimer.Tick += (_, _) => Remark(null);
        _talkTimer.Tick += (_, _) => Talk(null);
        _leaving.Tick += (_, _) => UpdateVisible();
        _watch.Tick += (_, _) => Watch();
        // Another monitor's scaling changes Remy's size, but its feet stay put.
        DpiChanged += (_, _) => Dispatcher.BeginInvoke(Look);
        _bubble.SizeChanged += (_, _) => PlaceBubble();
        _bubble.DpiChanged += (_, _) => Dispatcher.BeginInvoke(PlaceBubble);
        // Hiding pauses the animation where it is; showing carries on from there.
        IsVisibleChanged += (_, _) =>
        {
            _frameTimer.IsEnabled = _watch.IsEnabled = IsVisible;
            _chaseUntil = 0;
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
            Log($"{_logged} active={_behaviour.IsActive} busy={_behaviour.IsBusy} feet={_body.X:F0},{_body.Y:F0} window={_body.Ground:X} behind={_body.Behind}");
        }
        bool gazing = IsGazing && _animator.Pose == Pose.Idle;
        _image.Source = gazing ? _face!.Value.Blank[_animator.Frame] : _sprites[_animator.Pose][_animator.Frame];
        _eyes.Source = gazing ? _face!.Value.Features[_animator.Frame] : null;
        // This art faces right, or leans in from the right-hand side.
        _squash.ScaleX = _animator.Pose is Pose.RunRight or Pose.AllFours or Pose.Jump or Pose.Land or Pose.Touch or Pose.Tap or Pose.Peek or Pose.Over && _body.FacesLeft || LooksRight ? -1 : 1;
        _frameTimer.Interval = TimeSpan.FromMilliseconds(_animator.FrameMs);
        // Sitting down and getting up change the height.
        if (IsVisible && !_body.IsMoving && !IsHeld) Place();
        ShowBubble();
    }

    void ShowBubble()
    {
        if (!IsVisible) return;
        _bubble.Say(_remark ?? _words ?? _animator.Bubble);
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

    /// <summary>For the conversation: holds a pose and shows these words, for some time or until the next call. Null ends it.</summary>
    public void Talk(Pose? pose, string? words = null, TimeSpan? time = null)
    {
        _talkTimer.Stop();
        (_talking, _words) = (pose, words);
        if (time is { } limit)
        {
            _talkTimer.Interval = limit;
            _talkTimer.Start();
        }
        if (pose is not null && IsVisible && !IsHeld)
        {
            _chaseUntil = 0;
            if (_body.Pose is Pose.RunRight or Pose.AllFours)
            {
                _body.Stop();
                Arrive();
            }
        }
        var before = _animator.Pose;
        KeepTalking();
        // ShowFrame restarts the frame's time, so calling it for every word would freeze the mouth.
        if (_animator.Pose != before) ShowFrame();
        else ShowBubble();
    }

    /// <summary>Goes back to the conversation as soon as nothing is in the way.</summary>
    void KeepTalking()
    {
        if (_talking is null || (IsVisible && !IsHeld && !_body.IsMoving && !_leaving.IsEnabled)) _behaviour.Talk(_talking);
    }

    void Sense()
    {
        var signals = _signals.Read(Forms.Screen.FromRectangle(Pet).Bounds);
        if (signals.KeepAway != _keepAway)
        {
            _keepAway = signals.KeepAway;
            UpdateVisible();
        }
        if (!IsVisible || IsHeld) return;
        // Also catches anything the window events missed.
        Look();
        if (_body.IsMoving) return;
        FindIcons();
        // A click on the taskbar brings it to the front, over the legs hanging there.
        if (_animator.Pose == Pose.Sit) PutOnTop();
        _inTheWay = ReadDesk().CoversButtons(_body.X, _body.Y) ? _inTheWay + 1 : 0;
        // Covering a window's buttons for about six seconds is long enough.
        if (_inTheWay >= 3)
        {
            if (_animator.Pose == Pose.Sleep) { _animator.Play(new Step(Pose.Wake)); ShowFrame(); return; }
            if ((_animator.IsResting || _animator.Pose == Pose.Sit) && SetOff(mustMove: true)) return;
        }
        if (!_behaviour.Update(TimeSpan.FromMilliseconds(Environment.TickCount64), signals)) return;
        bool possible = _animator.Pose switch
        {
            Pose.RunRight => SetOff(),
            Pose.Curious => SetOff(watch: WindowTracker.Working()) || SetOff(),
            Pose.Sit => CanSit(),
            _ => true,
        };
        if (!possible) _animator.Play(new Step(Pose.Idle));
        ShowFrame();
    }

    public void Click(int count)
    {
        var pose = _animator.Pose;
        if (_behaviour.Click(TimeSpan.FromMilliseconds(Environment.TickCount64), count) is { } reply)
        {
            Remark(reply);
            Squash(0.92);
        }
        if (_animator.Pose == Pose.Giggle) Shake();
        else if (_animator.Pose == pose) return;
        if (pose == Pose.Pebbles) DropPebble();
        // Waking ends any sleepy mumbling.
        if (pose == Pose.Sleep) Remark(null);
        ShowFrame();
    }

    /// <summary>For the shortcut. Also brings back a Remy the user hid.</summary>
    public void Wake()
    {
        if (_leaving.IsEnabled)
        {
            _leaving.Stop();
            HiddenByUser = false;
        }
        else if (HiddenByUser)
        {
            ToggleVisible();
            return;
        }
        if (!IsVisible) return;
        Remark(_behaviour.Wake());
        if (_animator.Pose == Pose.Jump && !_body.IsMoving) Start([new(Pose.Jump, _body.X, _body.Y)], _body.Ground);
        ShowFrame();
    }

    /// <summary>The body bounces and rocks with laughter, less and less.</summary>
    void Shake()
    {
        _dangle.CenterY = 0;
        var rock = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        double[] angles = [2.5, -2.5, 2.5, -2, 2, -1.5, 1, 0];
        for (int i = 0; i < angles.Length; i++)
            rock.KeyFrames.Add(new EasingDoubleKeyFrame(angles[i], TimeSpan.FromMilliseconds(140 * (i + 1)), new SineEase { EasingMode = EasingMode.EaseInOut }));
        _dangle.BeginAnimation(RotateTransform.AngleProperty, rock);
        Squash(0.96, 5);
    }

    /// <summary>It falls out of the paws, bounces and rolls away.</summary>
    void DropPebble()
    {
        var spot = new TranslateTransform();
        var pebble = new Image { Source = Part(Pose.Pebbles, 6, PebbleArt), RenderTransform = spot };
        Pin(pebble, PebbleArt);
        // Art pixels: from the paws to the ground, and out to the side.
        double unit = Width / Sprites.WideCell;
        var time = TimeSpan.FromSeconds(0.9);
        var fall = new DoubleAnimation(100 * unit, (Sprites.CellHeight - PebbleArt.Height) * unit, time) { EasingFunction = new BounceEase { Bounces = 2, Bounciness = 3 } };
        var fade = new DoubleAnimation(0, TimeSpan.FromSeconds(0.4)) { BeginTime = TimeSpan.FromSeconds(1.4) };
        fade.Completed += (_, _) => _stage.Children.Remove(pebble);
        _stage.Children.Add(pebble);
        spot.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(100 * unit, 6 * unit, TimeSpan.FromSeconds(1.2)) { EasingFunction = new QuadraticEase() });
        spot.BeginAnimation(TranslateTransform.YProperty, fall);
        pebble.BeginAnimation(OpacityProperty, fade);
    }

    /// <summary>A piece of one frame, or null while that pose has no art.</summary>
    ImageSource? Part(Pose pose, int frame, Int32Rect part) => _sprites[pose][frame] is BitmapSource art ? new CroppedBitmap(art, part) : null;

    void Pin(Image image, Int32Rect part)
    {
        (image.Width, image.Height) = (part.Width * Width / Sprites.WideCell, part.Height * Width / Sprites.WideCell);
        (image.HorizontalAlignment, image.VerticalAlignment) = (HorizontalAlignment.Left, VerticalAlignment.Top);
    }

    void Squash(double to, int times = 1) =>
        _squash.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(90)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(times) });

    void PlaceBubble()
    {
        if (!_bubble.IsVisible) return;
        var pet = Pet;
        int empty = _animator.Pose == Pose.Sleep ? (int)(pet.Height * LyingGap) : 0;
        pet = pet with { Y = pet.Y + empty, Height = pet.Height - empty };
        _bubble.MoveTo(Motion.BubbleSpot(pet, _bubble.Bounds.Size, Area));
        _bubble.PointAt(pet);
    }

    /// <summary>Remy itself. The window is wider, with empty sides for the long poses; clicks pass through those.</summary>
    public Rectangle Pet
    {
        get
        {
            var window = Bounds;
            int side = Side(window);
            return new(window.X + side, window.Y, window.Width - 2 * side, window.Height);
        }
    }

    static int Side(Rectangle window) => window.Width * (Sprites.WideCell - Sprites.CellWidth) / 2 / Sprites.WideCell;

    void MovePet(Point p)
    {
        MoveTo(p with { X = p.X - Side(Bounds) });
        PlaceBubble();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var area = Forms.Screen.PrimaryScreen!.WorkingArea;
        _body.Drop(area.Right - Pet.Width / 2.0, area.Bottom, ReadDesk());
        _body.Step(0);
        Place();
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        // A static event would otherwise keep the window alive.
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _motion.Stop();
        _windows.Dispose();
        _frameTimer.Stop();
        _senses.Stop();
        _remarkTimer.Stop();
        _talkTimer.Stop();
        _leaving.Stop();
        _watch.Stop();
        _bubble.Close();
        base.OnClosed(e);
    }

    void OnDisplayChanged(object? sender, EventArgs e) => Dispatcher.BeginInvoke(() => Settle(_body.X, _body.Y));

    Rectangle Area => Forms.Screen.FromRectangle(Pet).WorkingArea;

    // Dragging

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _motion.Stop();
        var cursor = Pointer();
        var pet = Pet;
        (_grabX, _grabY) = (cursor.X - pet.X, cursor.Y - pet.Y);
        _dragged = false;
        _clicks = e.ClickCount;
        CaptureMouse();
    }

    protected override void OnMouseMove(System.Windows.Input.MouseEventArgs e)
    {
        if (!IsMouseCaptured || _dragged) return;
        var cursor = Pointer();
        var pet = Pet;
        // A slightly shaky click is still a click.
        if (Math.Abs(cursor.X - _grabX - pet.X) > ClickSlack || Math.Abs(cursor.Y - _grabY - pet.Y) > ClickSlack)
            PickUp(Random.Shared.Next(2) == 0 ? Pose.Hold : Pose.Scruff);
    }

    bool IsHeld => IsMouseCaptured || _dragged;

    /// <summary>Remy hangs from the cursor until LetGo. A sleeping Remy is just carried.</summary>
    public void PickUp(Pose how)
    {
        _dragged = true;
        _entering = false;
        _chaseUntil = 0;
        _cursorX = Pointer().X;
        // A laugh still running would block the swing.
        _dangle.BeginAnimation(RotateTransform.AngleProperty, null);
        _body.Stop();
        SyncCover();
        _movedAsleep = false;
        _travel = _animator.Play(new Step(how, 0)) ? how : null;
        ShowFrame();
        _motion.Start(Carry);
    }

    void Carry(double seconds)
    {
        var cursor = Pointer();
        var pet = Pet;
        if (_travel is not null)
        {
            // The art hangs from the middle of the top: by the paws, or by the skin of the neck.
            double ease = Math.Min(1, seconds * 12);
            _grabX += (pet.Width / 2.0 - _grabX) * ease;
            _grabY += (pet.Height * GripY - _grabY) * ease;

            // A small pendulum: the body trails behind the hand and swings out. More lean would leave the window.
            double lean = Math.Clamp((cursor.X - _cursorX) / Math.Max(seconds, 0.001) * 0.01, -8, 8);
            seconds = Math.Min(seconds, Motion.MaxStep);
            _swingSpeed += ((lean - _swing) * 80 - _swingSpeed * 5) * seconds;
            _swing = Math.Clamp(_swing + _swingSpeed * seconds, -9, 9);
            // Measured from the feet, like the squash.
            _dangle.CenterY = (GripY - 1) * Height;
            _dangle.Angle = _swing;
        }
        _cursorX = cursor.X;
        var wanted = new Rectangle((int)Math.Round(cursor.X - _grabX), (int)Math.Round(cursor.Y - _grabY), pet.Width, pet.Height);
        MovePet(Motion.KeepInside(wanted, Forms.Screen.FromPoint(cursor).WorkingArea));
    }

    public void LetGo()
    {
        _dragged = false;
        _motion.Stop();
        _dangle.Angle = _swing = _swingSpeed = 0;
        _movedAsleep = _animator.Pose == Pose.Sleep;
        var pet = Pet;
        Settle(pet.X + pet.Width / 2.0, pet.Bottom);
    }

    // Watching the cursor

    public bool IsGazing => _face is not null && (_gaze.X != 0 || _gaze.Y != 0);

    /// <summary>The eyes and nose follow a cursor that is close, and sometimes Remy runs after it.</summary>
    void Watch()
    {
        if (IsHeld) return;
        var cursor = Pointer();
        var pet = Pet;
        double x = cursor.X - (pet.X + pet.Width * 0.44), y = cursor.Y - (pet.Y + pet.Height * 0.34), distance = Math.Sqrt(x * x + y * y);
        bool near = distance < pet.Width * 2.5;
        var now = TimeSpan.FromMilliseconds(Environment.TickCount64);
        if (near != _cursorNear && _chaseUntil == 0 && !_body.IsMoving && (near ? _behaviour.WantsToMeet(now) : _behaviour.WantsToChase(now))) StartChase();
        _cursorNear = near;
        if (_chaseUntil != 0) Chase(cursor, pet);
        _watch.Interval = near || _chaseUntil != 0 || IsGazing ? Near : Far;

        // Up to 6 art pixels sideways and 4 up or down; less when the cursor is right on the face.
        double reach = near && _animator.Pose == Pose.Idle ? Math.Min(1, distance / (pet.Width * 0.4)) / Math.Max(distance, 1) * Width / Sprites.WideCell : 0;
        double toX = _gaze.X + (x * reach * 6 - _gaze.X) * 0.35, toY = _gaze.Y + (y * reach * 4 - _gaze.Y) * 0.35;
        if (reach == 0 && Math.Abs(toX) + Math.Abs(toY) < 0.1) toX = toY = 0;
        bool was = IsGazing;
        (_gaze.X, _gaze.Y) = (toX, toY);
        if (IsGazing != was) ShowFrame();
    }

    public void StartChase()
    {
        _chaseUntil = Environment.TickCount64 + (long)ChaseTime.TotalMilliseconds;
        _chaseFrom = _body.X;
    }

    void Chase(Point cursor, Rectangle pet)
    {
        bool caught = Math.Abs(cursor.X - _body.X) < pet.Width * 0.45 && cursor.Y > pet.Top - pet.Height * 0.2 && cursor.Y < pet.Bottom + pet.Height * 0.2;
        if (caught || Environment.TickCount64 > _chaseUntil)
        {
            _chaseUntil = 0;
            if (_body.Pose is not (null or Pose.AllFours)) return; // Fell off, or left on a trip.
            _body.Stop();
            Arrive();
            // When Remy hardly ran, the cursor came to it: jump at once. After a real chase, tap the cursor first.
            bool ran = Math.Abs(_body.X - _chaseFrom) > pet.Width;
            if (caught) _animator.Play(new Step(Pose.Touch, From: ran ? TapFrame : StartledFrame));
            if (caught || ran) Remark(!caught ? "Hmph! Too fast." : ran ? "Gotcha!" : "Eep! You startled me!");
            ShowFrame();
        }
        else if (Math.Abs(cursor.X - _body.X) > pet.Width * 0.3 && _body.Follow(cursor.X)) Continue();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        bool click = IsMouseCaptured && !_dragged;
        ReleaseMouseCapture();
        if (click) Click(_clicks);
    }

    // Also reached when Windows takes the mouse away mid-drag.
    protected override void OnLostMouseCapture(System.Windows.Input.MouseEventArgs e)
    {
        if (_dragged) LetGo();
        // A click only paused the journey.
        else Look();
    }

    // Moving

    Desk ReadDesk() => new(WindowTracker.Read(), [.. Forms.Screen.AllScreens.Select(s => s.WorkingArea)], Pet.Size);

    /// <summary>Puts the window where the body is.</summary>
    void Place()
    {
        var pet = Pet;
        double below = _animator.Pose is Pose.Sit or Pose.Tap ? LegDrop : 0;
        // One pixel up, because the bottom edge already belongs to the taskbar or the next screen.
        var area = Forms.Screen.FromPoint(new Point((int)_body.X, (int)_body.Y - 1)).WorkingArea;
        var spot = new Point((int)Math.Round(_body.X - pet.Width / 2.0), (int)Math.Round(_body.Y - pet.Height * (1 - FeetGap - below)));
        // Only the empty strip under the feet may stick out below, and legs or an arm over the taskbar. Sideways, half of Remy may, to hide in a corner.
        spot.Y = Motion.KeepInside(new Rectangle(spot, pet.Size), area with { Height = area.Height + (int)Math.Ceiling(pet.Height * (FeetGap + below)) }).Y;
        if (spot != pet.Location) MovePet(spot);
    }

    /// <summary>Reacts to windows that moved, closed or came to the front.</summary>
    void Look()
    {
        if (!IsVisible || IsHeld) return;
        _body.See(ReadDesk());
        Place();
        Continue();
    }

    /// <summary>Lets go of Remy here, pulled back on screen if needed.</summary>
    public void Settle(double x, double y)
    {
        _body.Stop();
        SyncCover();
        if (!IsVisible) return;
        var size = Pet.Size;
        var area = Forms.Screen.FromPoint(new Point((int)x, (int)y - 1)).WorkingArea;
        _body.Drop(Math.Clamp(x, area.Left + size.Width / 2.0, area.Right - size.Width / 2.0), Math.Clamp(y, area.Top + size.Height, area.Bottom), ReadDesk());
        Continue();
    }

    /// <summary>Starts a trip somewhere. Returns false when there is nowhere to go.</summary>
    public bool SetOff(bool mustMove = false, IntPtr? watch = null, bool onward = false)
    {
        var desk = ReadDesk();
        _body.See(desk);
        if (_body.IsMoving || Roam.Plan(_body, desk, Pet.Size, Random.Shared, _icons, mustMove, watch, onward) is not { } trip) return false;
        // Gets up first; few poses can start walking.
        if (!onward) _animator.Play(new Step(Pose.Idle));
        Start(trip.Legs, trip.Target);
        return true;
    }

    public void Start(Leg[] legs, IntPtr target)
    {
        _body.Go(legs, target);
        Continue();
    }

    /// <summary>Icons rarely move, so an old answer will do.</summary>
    async void FindIcons()
    {
        if (Environment.TickCount64 - _iconsAt < IconsAge) return;
        _iconsAt = Environment.TickCount64;
        _icons = await Task.Run(TaskbarIcons.Read);
    }

    void Continue()
    {
        if (_body.IsMoving && !_motion.IsRunning) _motion.Start(Move);
        else if (!_body.IsMoving) Arrive();
    }

    void Move(double seconds)
    {
        _body.Step(seconds);
        if (!_body.IsMoving) { Place(); Arrive(); return; }
        SyncPose();
        Place();
        SyncCover();
    }

    void Arrive()
    {
        _motion.Stop();
        SyncPose();
        SyncCover();
    }

    /// <summary>Shows the pose the movement needs. A sleeping Remy stays asleep, even while falling.</summary>
    void SyncPose()
    {
        if (_body.Pose == _travel) return;
        var last = _travel;
        _travel = _body.Pose;
        if (_travel is { } pose)
        {
            _animator.Play(new Step(pose, 0));
            // The icon it pats is on the taskbar, which can be in front.
            if (pose == Pose.Tap) PutOnTop();
        }
        else if (_animator.Pose != last) { }
        else if (_entering)
        {
            _entering = false;
            Remark(_behaviour.Enter());
            Squash(0.8);
        }
        else if (last == Pose.Jump && _behaviour.Land(_body.LastDrop, Area.Height) is { Length: > 0 } landing)
        {
            _animator.Play(landing);
            Squash(0.8);
        }
        // Sometimes a landing on one window is the start of the next jump.
        else if (last == Pose.Jump && _body.LastDrop == 0 && _body.Ground != IntPtr.Zero && _hops < 3 && Random.Shared.Next(2) == 0 && SetOff(onward: true))
        {
            _hops++;
            return;
        }
        // Rests on the edge after getting there; on the taskbar only sometimes.
        else
        {
            _hops = 0;
            _animator.Play(last == Pose.Jump && CanSit() && (_body.Ground != IntPtr.Zero || Random.Shared.Next(2) == 0) ? _behaviour.Sitting() : [new Step(Pose.Idle)]);
        }
        ShowFrame();
    }

    int _hops;

    /// <summary>On a window, unless the legs would hang over its buttons, or on a taskbar that has room for them.</summary>
    bool CanSit()
    {
        double legs = Pet.Height * LegDrop;
        if (_body.Ground != IntPtr.Zero) return !ReadDesk().CoversButtons(_body.X, _body.Y + legs);
        var screen = Forms.Screen.FromPoint(new Point((int)_body.X, (int)_body.Y - 1));
        return screen.Bounds.Bottom - screen.WorkingArea.Bottom >= legs;
    }

    /// <summary>Looking around the left side of a window; the art leans to the left.</summary>
    bool LooksRight => _animator.Pose == Pose.Lean && _body.Cover is { } window && window.X + window.Width / 2 > _body.X;

    /// <summary>Hides the part of Remy that is behind a window, and lets it hold the edge.</summary>
    void SyncCover()
    {
        if (_body.Cover is not { } window)
        {
            _stage.Clip = null;
            foreach (var paw in _paws) paw.Visibility = Visibility.Hidden;
            return;
        }
        // From screen pixels to units in this window.
        var bounds = Bounds;
        double scale = Width / bounds.Width, unit = Width / Sprites.WideCell;
        var cover = new Rect((window.X - bounds.X) * scale, (window.Y - bounds.Y) * scale, window.Width * scale, window.Height * scale);
        _stage.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, Width, Height)), new RectangleGeometry(cover));

        const double Grip = 9; // How far a paw reaches over the edge, to its middle.
        double middle = Width / 2;
        for (int i = 0; i < _paws.Length; i++)
        {
            double x, y, turn;
            bool holds;
            if (_body.Pose == Pose.Over)
            {
                // On both sides of the head, which leans to one side.
                x = middle + (i == 0 ? -76 : 36) * unit * _squash.ScaleX;
                (y, turn) = (cover.Top + Grip * unit, 180);
                holds = cover.Top < Height * 0.7;
            }
            else
            {
                bool right = LooksRight;
                double edge = right ? cover.Left : cover.Right;
                (x, y, turn) = (edge + (right ? Grip : -Grip) * unit, (i == 0 ? 114 : 143) * unit, right ? 90 : -90);
                // The arms in the art reach this far.
                holds = Math.Abs(edge - middle) <= 97 * unit;
            }
            var paw = _paws[i];
            paw.Visibility = holds ? Visibility.Visible : Visibility.Hidden;
            paw.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            paw.RenderTransform = new TransformGroup { Children = { new RotateTransform(turn), new TranslateTransform(x - paw.Width / 2, y - paw.Height / 2) } };
        }
    }

    /// <summary>What the user chose. Remy can also be away for a full-screen app.</summary>
    public bool HiddenByUser { get; private set; }

    /// <summary>Waves goodbye and hides, or drops back in. Asked again while waving, Remy hides at once.</summary>
    public void ToggleVisible()
    {
        if (!_leaving.IsEnabled)
        {
            HiddenByUser = !HiddenByUser;
            if (IsVisible) { Leave(); return; }
            if (!HiddenByUser && !_keepAway) { Enter(); return; }
        }
        UpdateVisible();
    }

    void Leave()
    {
        _entering = false;
        _chaseUntil = 0;
        if (_body.Pose is Pose.RunRight or Pose.AllFours)
        {
            _body.Stop();
            Arrive();
        }
        Remark(_behaviour.Goodbye(!_body.IsMoving && !IsHeld));
        ShowFrame();
        _leaving.Start();
    }

    void Enter()
    {
        _animator.Reset();
        _travel = null;
        _movedAsleep = false;
        _entering = true;
        var (pet, area) = (Pet, Area);
        // All before showing, so that Remy is not seen where it was.
        var spot = Motion.KeepInside(pet with { Y = area.Top }, area);
        MovePet(spot);
        _body.Drop(spot.X + pet.Width / 2.0, spot.Y + pet.Height, ReadDesk());
        Show();
        Continue();
    }

    void UpdateVisible()
    {
        _leaving.Stop();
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
            Settle(_body.X, _body.Y);
        }
    }

    /// <summary>Walks along the floor, then rests, and writes the measured cost to a file.</summary>
    public async Task MeasureAsync(string file)
    {
        await Task.Delay(2000);
        var area = Area;
        int updates = 0;
        var worst = TimeSpan.Zero;
        var clock = Stopwatch.StartNew();
        var previous = TimeSpan.Zero;

        void Walk(double seconds)
        {
            double half = Pet.Width / 2.0;
            if (!_body.IsMoving) _body.Go([new(Pose.RunRight, area.Left + half, area.Bottom), new(Pose.RunRight, area.Right - half, area.Bottom)], 0);
            _body.Step(seconds);
            Place();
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
        _body.Stop();
        await Task.Delay(500);
        double still = await CpuPercent(5000);

        using var process = Process.GetCurrentProcess();
        File.WriteAllText(file, FormattableString.Invariant(
            $"updates/s {rate:F1}; longest gap {worst.TotalMilliseconds:F0} ms; CPU moving {moving:F2}%, still {still:F2}%; memory {process.WorkingSet64 >> 20} MB working set, {process.PrivateMemorySize64 >> 20} MB private; window {Bounds}; area {area}"));
    }
}
