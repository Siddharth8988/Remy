using System.Drawing;

namespace Remy;

/// <summary>One part of a journey: go to a spot in this pose, then wait there.</summary>
/// <param name="Behind">Hidden behind the window the journey leads to, except for what sticks out.</param>
public sealed record Leg(Pose Pose, double X, double Y, double Wait = 0, bool Behind = false);

/// <summary>
/// Where Remy is and how it moves. Positions are the point between its feet, in physical pixels.
/// It always stands on a surface, follows a journey between two, or falls to the next one.
/// </summary>
public sealed class Body
{
    // A drop this far below an edge still counts as putting Remy on it.
    const int Reach = 24;

    readonly Queue<Leg> _legs = new();
    Leg? _leg;
    Desk _desk = new([], [], default);
    (double X, double Y) _from;
    double _time, _speed, _edge, _fellFrom;
    bool _falling, _allFours;
    IntPtr _target;

    public double X { get; private set; }
    public double Y { get; private set; }
    /// <summary>The window Remy stands on; zero for the bottom of the screen.</summary>
    public IntPtr Ground { get; private set; }
    public bool IsMoving => _falling || _leg is not null;
    /// <summary>The pose this movement needs, or null when standing.</summary>
    public Pose? Pose => _falling ? Remy.Pose.Jump : _allFours ? Remy.Pose.AllFours : _leg?.Pose;
    public bool Behind => _leg?.Behind ?? false;
    /// <summary>The window Remy is behind, or null.</summary>
    public Rectangle? Cover => Behind ? Find(_desk, _target) : null;
    public bool FacesLeft { get; private set; }
    /// <summary>How far the last landing fell; 0 after a jump.</summary>
    public double LastDrop { get; private set; }

    /// <summary>Lets go at this spot. Remy falls until something holds it.</summary>
    public void Drop(double x, double y, Desk desk)
    {
        _desk = desk;
        (X, Y) = (x, y);
        Fall();
    }

    /// <param name="target">The window the journey leads to.</param>
    public void Go(IEnumerable<Leg> legs, IntPtr target)
    {
        _legs.Clear();
        foreach (var leg in legs) _legs.Enqueue(leg);
        _target = target;
        LastDrop = 0;
        Next();
    }

    /// <summary>Runs after something on the current surface, never off it or up. Call again as the target moves.</summary>
    /// <returns>False when already as close as it can get, or busy with another movement.</returns>
    public bool Follow(double x)
    {
        if (_falling || _leg is { Pose: not Remy.Pose.RunRight } || _desk.Under(X, Y) is not { } here) return false;
        double half = _desk.PetWidth / 2.0, goal = Math.Clamp(x, here.Left + half, here.Right - half);
        if (Math.Abs(goal - X) < 2) return false;
        Go([new(Remy.Pose.RunRight, goal, Y)], here.Window);
        _allFours = true;
        return true;
    }

    /// <summary>Call when windows changed. Remy rides along with its window, or falls when it is gone.</summary>
    public void See(Desk desk)
    {
        var old = _desk;
        _desk = desk;
        if (_falling) return;
        if (_leg is not null)
        {
            if (Find(old, Ground) == Find(desk, Ground) && Find(old, _target) == Find(desk, _target)) return;
            bool standing = _leg.Behind || _leg.Pose == Remy.Pose.RunRight;
            Stop();
            if (!standing) { Fall(); return; }
        }
        if (Find(old, Ground) is { } before && Find(desk, Ground) is { } now)
        {
            // Resizing from the left also moves the left side, but nothing slides under Remy's feet.
            if (before.Width == now.Width) X += now.X - before.X;
            Y += now.Y - before.Y;
        }
        if (desk.Under(X, Y) is not { } surface || surface.Window != Ground) Fall();
    }

    /// <summary>Ends a journey where it is, as when Remy is picked up.</summary>
    public void Stop()
    {
        if (Behind) Y = _edge;
        _legs.Clear();
        _leg = null;
        _falling = _allFours = false;
    }

    public void Step(double seconds)
    {
        // A stalled frame must not turn into one huge jump.
        seconds = Math.Min(seconds, Motion.MaxStep);
        if (_falling)
        {
            if (_desk.Below(X, Y - Reach) is not { } floor) return;
            (Y, _speed) = Motion.Fall(Y, _speed, seconds, floor.Y);
            if (Y == floor.Y) (_falling, Ground, LastDrop) = (false, floor.Window, Y - _fellFrom);
            return;
        }
        if (_leg is not { } leg) return;
        _time += seconds;
        double travel;
        if (leg.Pose == Remy.Pose.Jump)
        {
            (X, Y, travel) = Motion.Leap(_from, (leg.X, leg.Y), _time);
        }
        else
        {
            double dx = leg.X - _from.X, dy = leg.Y - _from.Y;
            travel = Math.Sqrt(dx * dx + dy * dy) / (_allFours ? Motion.AllFoursSpeed : leg.Pose == Remy.Pose.RunRight ? Motion.WalkSpeed : Motion.ClimbSpeed);
            double part = travel == 0 ? 1 : Math.Min(1, _time / travel);
            // Exact at the end, or rounding could miss the surface.
            (X, Y) = part == 1 ? (leg.X, leg.Y) : (_from.X + dx * part, _from.Y + dy * part);
        }
        if (_time >= travel + leg.Wait) Next();
    }

    void Next()
    {
        (_from, _time) = ((X, Y), 0);
        bool wasBehind = Behind;
        if (_legs.TryDequeue(out _leg))
        {
            if (!wasBehind) _edge = Y;
            if (_leg.X != X) FacesLeft = _leg.X < X;
            _allFours = _leg.Pose == Remy.Pose.RunRight && Math.Abs(_leg.X - X) > _desk.LongWalk;
            return;
        }
        _allFours = false;
        if (_desk.Under(X, Y) is { } surface) Ground = surface.Window;
        else Fall();
    }

    void Fall()
    {
        Stop();
        _speed = 0;
        _falling = true;
        if (_desk.Surfaces.Count == 0) return;
        // A window can carry Remy off the side of the screen, or the screen can shrink.
        if (!_desk.Surfaces.Any(s => s.Holds(X)))
            X = _desk.Surfaces.Select(s => Math.Clamp(X, s.Left, s.Right)).MinBy(x => Math.Abs(x - X));
        _fellFrom = Y = Math.Min(Y, _desk.Surfaces.Where(s => s.Holds(X)).Max(s => s.Y));
    }

    static Rectangle? Find(Desk desk, IntPtr window) =>
        desk.Windows.Where(w => w.Id == window).Select(w => (Rectangle?)w.Bounds).FirstOrDefault();
}
