using System.Drawing;

namespace Remy;

/// <summary>Chooses where Remy goes next.</summary>
public static class Roam
{
    /// <summary>How far Remy's middle is from the edge it looks around, in widths of Remy. Puts its cheek on the edge.</summary>
    public const double LookOut = 0.36;

    enum Kind { Walk, Jump, Leave, Climb, Peek, Look, Hide, Touch }

    /// <param name="icons">Taskbar icons to touch.</param>
    /// <param name="mustMove">Remy is in the way, so staying around to peek is no option.</param>
    /// <param name="watch">The window Remy is curious about: only ways to look at that one count.</param>
    /// <param name="onward">Just landed on a window: only jumps to another one count.</param>
    /// <returns>Null when there is nowhere good to go.</returns>
    public static (Leg[] Legs, IntPtr Target)? Plan(Body body, Desk desk, Size pet, Random random, IReadOnlyList<Rectangle> icons,
        bool mustMove = false, IntPtr? watch = null, bool onward = false)
    {
        if (desk.Under(body.X, body.Y) is not { } here) return null;
        double half = pet.Width / 2.0;
        // Higher edges have to be climbed.
        double maxRise = pet.Height * 1.6, maxGap = pet.Width * 2.5;
        double Clamp(double x, Surface s) => Math.Clamp(x, s.Left + half, s.Right - half);
        // Somewhere on the surface that is not further than this from where Remy can walk now.
        double? Spot(Surface s, double reach)
        {
            double low = Math.Max(s.Left, here.Left - reach) + half, high = Math.Min(s.Right, here.Right + reach) - half;
            if (low > high) return null;
            for (int i = 0; i < 10; i++)
            {
                double x = low + random.NextDouble() * (high - low);
                if (!desk.CoversButtons(x, s.Y)) return x;
            }
            return null;
        }

        var options = new List<(Kind Kind, Leg[] Legs, IntPtr Target)>();

        if (Spot(here, 0) is { } walk && Math.Abs(walk - body.X) > half)
            options.Add((Kind.Walk, [new(Pose.RunRight, walk, here.Y)], here.Window));

        foreach (var there in desk.Surfaces.Where(s => s != here))
        {
            double rise = here.Y - there.Y;
            if (rise <= maxRise)
            {
                if (Spot(there, maxGap) is { } land)
                    options.Add((there.Window == IntPtr.Zero && here.Window != IntPtr.Zero ? Kind.Leave : Kind.Jump, [new(Pose.RunRight, Clamp(land, here), here.Y), new(Pose.Jump, land, there.Y)], there.Window));
                continue;
            }
            var window = desk.Windows.First(w => w.Id == there.Window).Bounds;
            foreach (bool left in new[] { true, false })
            {
                // Only a corner that shows can be climbed, with room for Remy beside it.
                if (left ? there.Left != window.Left : there.Right != window.Right) continue;
                double side = left ? window.Left - half : window.Right + half, land = Clamp(side, there);
                if (side < here.Left + half || side > here.Right - half || desk.CoversButtons(land, there.Y)) continue;
                double grip = Math.Min(here.Y, window.Bottom + pet.Height / 2), hang = there.Y + pet.Height;
                if (here.Y - grip > maxRise || grip < hang) continue;
                var legs = new List<Leg> { new(Pose.RunRight, side, here.Y) };
                if (grip < here.Y) legs.Add(new(Pose.Jump, side, grip));
                legs.AddRange([new(Pose.Climb, side, hang), new(Pose.Hang, side, hang, 1.5), new(Pose.Jump, land, there.Y)]);
                options.Add((Kind.Climb, [.. legs], there.Window));
            }
        }

        if (here.Window == IntPtr.Zero && !mustMove)
            foreach (var (edge, inside) in new[] { (here.Left, half), (here.Right, -half) })
            {
                // Half of Remy slips off the screen, so another screen there would show it.
                if (desk.Surfaces.Any(s => s.Window == IntPtr.Zero && s != here && s.Holds(edge)) || desk.CoversButtons(edge, here.Y) || desk.CoversButtons(edge + inside, here.Y)) continue;
                options.Add((Kind.Hide, [new(Pose.RunRight, edge, here.Y), new(Pose.Peek, edge, here.Y, 8.4), new(Pose.RunRight, edge + inside, here.Y)], IntPtr.Zero));
            }

        if (here.Window == IntPtr.Zero && !mustMove)
            // Only icons right under Remy's feet; a hidden or upright taskbar has none there.
            foreach (var icon in icons.Where(i => Math.Abs(i.Top - here.Y) < pet.Height / 4))
            {
                // Remy reaches down in the direction it walked, so it stops just short of the icon.
                double middle = icon.X + icon.Width / 2.0, beside = middle + Math.Sign(body.X - middle) * pet.Width * 0.46;
                if (Math.Abs(body.X - middle) <= Math.Abs(beside - middle)) continue;
                if (beside < here.Left + half || beside > here.Right - half || desk.CoversButtons(beside, here.Y)) continue;
                options.Add((Kind.Touch, [new(Pose.RunRight, beside, here.Y), new(Pose.Tap, beside, here.Y, Clip.All[Pose.Tap].FrameMs.Sum() / 1000.0)], IntPtr.Zero));
            }

        bool Tall(IntPtr id) => desk.Windows.First(w => w.Id == id).Bounds.Height > pet.Height;
        // Ducks behind the window and looks over its top.
        Leg[] Over(double x, double y) => [new(Pose.Over, x, y + pet.Height / 2, 5, true), new(Pose.Over, x, y, 0, true)];
        if (here.Window != IntPtr.Zero && !mustMove && Tall(here.Window)) options.Add((Kind.Peek, Over(body.X, here.Y), here.Window));

        if (onward) options.RemoveAll(o => o.Kind != Kind.Jump || o.Target == here.Window);
        if (watch is { } id)
        {
            if (desk.Windows.Where(w => w.Id == id).Select(w => (Rectangle?)w.Bounds).FirstOrDefault() is not { } seen) return null;
            var ways = options.Where(o => o.Target == id && (o.Kind == Kind.Peek || o.Kind is Kind.Jump or Kind.Climb && Tall(id)))
                .Select(o => o.Kind == Kind.Peek ? o : o with { Legs = [.. o.Legs, .. Over(o.Legs[^1].X, o.Legs[^1].Y)] }).ToList();
            // From beside it, half hidden, holding its edge. It has to reach from above Remy's head to below its paws.
            if (here.Window == IntPtr.Zero && seen.Top <= here.Y - pet.Height && seen.Bottom >= here.Y - pet.Height * 0.25)
                foreach (var (edge, way) in new[] { (seen.Right, 1), (seen.Left, -1) })
                {
                    double at = edge + way * pet.Width * LookOut, beside = Clamp(edge + way * half, here), far = at + way * pet.Width * 0.35;
                    if (far < here.Left || far > here.Right || edge < here.Left || edge > here.Right || desk.CoversButtons(at, here.Y) || desk.CoversButtons(beside, here.Y)) continue;
                    if (desk.Windows.TakeWhile(w => w.Id != id).Any(w => w.Bounds.Contains(edge, (int)here.Y - pet.Height / 2))) continue;
                    ways.Add((Kind.Look, [new(Pose.RunRight, beside, here.Y), new(Pose.Lean, at, here.Y, 6.6, true), new(Pose.Lean, beside, here.Y, 0, true)], id));
                }
            // It leaves no room, as when maximised: then from the side of the screen.
            if (ways.Count == 0 && body.X > seen.Left && body.X < seen.Right) ways.AddRange(options.Where(o => o.Kind == Kind.Hide));
            options = ways;
        }

        if (options.Count == 0) return null;
        // By kind first, or many open windows would mean nothing but jumping. The fun ones are seldom possible, so they go first when they are.
        var kinds = options.Select(o => o.Kind).Distinct().SelectMany(k => Enumerable.Repeat(k, k switch { Kind.Touch => 5, Kind.Climb or Kind.Jump => 3, _ => 1 })).ToList();
        var kind = kinds[random.Next(kinds.Count)];
        var chosen = options.Where(o => o.Kind == kind).ToList();
        var pick = chosen[random.Next(chosen.Count)];
        return (pick.Legs, pick.Target);
    }
}
