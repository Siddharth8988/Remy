using System.Drawing;

namespace Remy;

/// <summary>Movement rules, in physical pixels. No window code, so they can be tested.</summary>
public static class Motion
{
    const double Gravity = 2600;
    public const double MaxStep = 0.05;
    public const double WalkSpeed = 200, AllFoursSpeed = 280, ClimbSpeed = 130;
    /// <summary>How far a jump rises above its higher end.</summary>
    const double Hop = 40;

    /// <summary>Moves the pet the shortest distance that puts it inside the area.</summary>
    public static Point KeepInside(Rectangle pet, Rectangle area) => new(
        Math.Max(area.Left, Math.Min(pet.X, area.Right - pet.Width)),
        Math.Max(area.Top, Math.Min(pet.Y, area.Bottom - pet.Height)));

    /// <summary>Above the pet, or beside it on the roomier side when there is no space above.</summary>
    public static Point BubbleSpot(Rectangle pet, Size bubble, Rectangle area)
    {
        int x = pet.X + (pet.Width - bubble.Width) / 2, y = pet.Y - bubble.Height;
        if (y < area.Top)
        {
            y = pet.Y;
            x = pet.X - area.Left > area.Right - pet.Right ? pet.X - bubble.Width : pet.Right;
        }
        return KeepInside(new Rectangle(new Point(x, y), bubble), area);
    }

    /// <summary>Beside the pet on the roomier side, clear of its speech bubble.</summary>
    public static Point ChatSpot(Rectangle pet, Size chat, Rectangle area)
    {
        // The bubble is wider than Remy.
        int gap = pet.Width * 2 / 5;
        int x = pet.X - area.Left > area.Right - pet.Right ? pet.X - gap - chat.Width : pet.Right + gap;
        // Near the top of the screen, the bubble may be on that side too.
        int y = pet.Y - area.Top < pet.Height ? pet.Bottom : pet.Bottom - chat.Height;
        return KeepInside(new Rectangle(new Point(x, y), chat), area);
    }

    /// <summary>One step of a fall. Speed returns to 0 on landing.</summary>
    public static (double Y, double Speed) Fall(double y, double speed, double seconds, double floor)
    {
        // A stalled frame must not turn into one huge jump.
        seconds = Math.Min(seconds, MaxStep);
        speed += Gravity * seconds;
        y += speed * seconds;
        return y >= floor ? (floor, 0) : (y, speed);
    }

    /// <summary>Where a jump is after some time, and how long the whole jump takes. It ends exactly on its target.</summary>
    public static (double X, double Y, double Total) Leap((double X, double Y) from, (double X, double Y) to, double time)
    {
        double top = Math.Min(from.Y, to.Y) - Hop;
        double rise = Math.Sqrt(2 * (from.Y - top) / Gravity), total = rise + Math.Sqrt(2 * (to.Y - top) / Gravity);
        if (time >= total) return (to.X, to.Y, total);
        double left = time - rise;
        return (from.X + (to.X - from.X) * time / total, top + Gravity * left * left / 2, total);
    }
}
