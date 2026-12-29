using System.Drawing;

namespace Remy;

/// <summary>Movement rules, in physical pixels. No window code, so they can be tested.</summary>
public static class Motion
{
    const double Gravity = 2600;
    const double MaxStep = 0.05;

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

    /// <summary>One step of a fall. Speed returns to 0 on landing.</summary>
    public static (double Y, double Speed) Fall(double y, double speed, double seconds, double floor)
    {
        // A stalled frame must not turn into one huge jump.
        seconds = Math.Min(seconds, MaxStep);
        speed += Gravity * seconds;
        y += speed * seconds;
        return y >= floor ? (floor, 0) : (y, speed);
    }
}
