using System.Drawing;

namespace Remy;

/// <param name="Bounds">What the user sees of the window, without its invisible resize border.</param>
public readonly record struct AppWindow(IntPtr Id, Rectangle Bounds);

/// <summary>A straight edge Remy can stand on.</summary>
/// <param name="Window">The window it belongs to; zero for the bottom of a screen.</param>
public readonly record struct Surface(IntPtr Window, int Left, int Right, int Y)
{
    public bool Holds(double x) => x >= Left && x <= Right;
}

/// <summary>Everything Remy can stand on or must not cover, in physical pixels. No Windows calls, so it can be tested.</summary>
public sealed class Desk
{
    /// <summary>A walk longer than this is worth going down on all fours for.</summary>
    public double LongWalk => _pet.Width * 2.5;

    public int PetWidth => _pet.Width;

    readonly Size _pet;
    readonly Rectangle[] _buttons;

    public IReadOnlyList<AppWindow> Windows { get; }
    public IReadOnlyList<Surface> Surfaces { get; }

    /// <param name="windows">Visible windows, front to back.</param>
    /// <param name="areas">The working area of each screen.</param>
    public Desk(IReadOnlyList<AppWindow> windows, IReadOnlyList<Rectangle> areas, Size pet)
    {
        _pet = pet;
        Windows = windows;
        var surfaces = new List<Surface>();
        var buttons = new List<Rectangle>();
        // The pet is 128 units wide at any scaling; minimise, maximise and close take about 140 by 32.
        int width = pet.Width * 140 / 128, height = pet.Width * 32 / 128;
        for (int i = 0; i < windows.Count; i++)
        {
            var (id, b) = windows[i];
            var inFront = windows.Take(i).Select(w => w.Bounds).ToList();

            var corner = new Rectangle(b.Right - width, b.Top, width, height);
            if (!inFront.Any(f => f.Contains(corner.X + width / 2, corner.Y + height / 2))) buttons.Add(corner);

            foreach (var area in areas)
            {
                // No room to stand on a maximised window, or one near the top of the screen.
                if (b.Top - pet.Height < area.Top || b.Top >= area.Bottom) continue;
                foreach (var (left, right) in Visible(Math.Max(b.Left, area.Left), Math.Min(b.Right, area.Right), b.Top, inFront))
                    if (right - left >= pet.Width) surfaces.Add(new(id, left, right, b.Top));
            }
        }
        surfaces.AddRange(areas.Select(a => new Surface(IntPtr.Zero, a.Left, a.Right, a.Bottom)));
        Surfaces = surfaces;
        _buttons = [.. buttons];
    }

    /// <summary>The parts of a horizontal line that no window in front covers.</summary>
    static List<(int Left, int Right)> Visible(int left, int right, int y, List<Rectangle> inFront)
    {
        List<(int Left, int Right)> parts = left < right ? [(left, right)] : [];
        foreach (var f in inFront.Where(f => f.Top <= y && f.Bottom > y))
            parts = [.. parts.SelectMany(p => new[] { (p.Left, Math.Min(p.Right, f.Left)), (Math.Max(p.Left, f.Right), p.Right) })
                .Where(p => p.Item1 < p.Item2)];
        return parts;
    }

    /// <summary>The surface at exactly this spot, if any.</summary>
    public Surface? Under(double x, double y) =>
        Surfaces.Where(s => s.Holds(x) && Math.Abs(s.Y - y) < 1).Select(s => (Surface?)s).FirstOrDefault();

    /// <summary>The first surface at or below this height, or null when off every screen.</summary>
    public Surface? Below(double x, double y) =>
        Surfaces.Where(s => s.Holds(x) && s.Y >= y).OrderBy(s => s.Y).Select(s => (Surface?)s).FirstOrDefault();

    /// <summary>True when Remy, with its feet here, would sit on a window's minimise, maximise or close button.</summary>
    public bool CoversButtons(double x, double y)
    {
        var pet = new Rectangle((int)x - _pet.Width / 2, (int)y - _pet.Height, _pet.Width, _pet.Height);
        return _buttons.Any(pet.IntersectsWith);
    }
}
