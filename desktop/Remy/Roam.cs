using System.Drawing;

namespace Remy;

/// <summary>Chooses where Remy goes next.</summary>
public static class Roam
{
    enum Kind { Walk, Jump, Climb, Peek, Hide, Touch }

    /// <param name="explore">The PC is quiet. Otherwise Remy keeps to the bottom of the screen, out of the way.</param>
    /// <param name="icons">Taskbar icons to touch.</param>
    /// <param name="mustMove">Remy is in the way, so staying around to peek is no option.</param>
    /// <returns>Null when there is nowhere good to go.</returns>
    public static (Leg[] Legs, IntPtr Target)? Plan(Body body, Desk desk, Size pet, Random random, bool explore, IReadOnlyList<Rectangle> icons, bool mustMove = false)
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

        if ((explore || here.Window == IntPtr.Zero) && Spot(here, 0) is { } walk && Math.Abs(walk - body.X) > half)
            options.Add((Kind.Walk, [new(Pose.RunRight, walk, here.Y)], here.Window));

        foreach (var there in desk.Surfaces.Where(s => s != here && (explore || s.Window == IntPtr.Zero)))
        {
            double rise = here.Y - there.Y;
            if (rise <= maxRise)
            {
                if (Spot(there, maxGap) is { } land)
                    options.Add((Kind.Jump, [new(Pose.RunRight, Clamp(land, here), here.Y), new(Pose.Jump, land, there.Y)], there.Window));
                continue;
            }
            if (!explore) continue;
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

        if (here.Window == IntPtr.Zero && explore && !mustMove)
            foreach (var (edge, inside) in new[] { (here.Left, half), (here.Right, -half) })
            {
                // Half of Remy slips off the screen, so another screen there would show it.
                if (desk.Surfaces.Any(s => s.Window == IntPtr.Zero && s != here && s.Holds(edge)) || desk.CoversButtons(edge, here.Y) || desk.CoversButtons(edge + inside, here.Y)) continue;
                options.Add((Kind.Hide, [new(Pose.RunRight, edge, here.Y), new(Pose.Peek, edge, here.Y, 8.4), new(Pose.RunRight, edge + inside, here.Y)], IntPtr.Zero));
            }

        if (here.Window == IntPtr.Zero && explore && !mustMove)
            // Only icons right under Remy's feet; a hidden or upright taskbar has none there.
            foreach (var icon in icons.Where(i => Math.Abs(i.Top - here.Y) < pet.Height / 4))
            {
                // Remy reaches out in the direction it walked, so it stops just short of the icon.
                double middle = icon.X + icon.Width / 2.0, beside = middle + Math.Sign(body.X - middle) * pet.Width * 0.36;
                if (Math.Abs(body.X - middle) <= Math.Abs(beside - middle)) continue;
                if (beside < here.Left + half || beside > here.Right - half || desk.CoversButtons(beside, here.Y)) continue;
                options.Add((Kind.Touch, [new(Pose.RunRight, beside, here.Y), new(Pose.Touch, beside, here.Y, 2.3)], IntPtr.Zero));
            }

        if (explore && here.Window != IntPtr.Zero && !mustMove && desk.Windows.First(w => w.Id == here.Window).Bounds.Height > pet.Height)
        {
            double low = here.Y + pet.Height / 2;
            options.Add((Kind.Peek, [new(Pose.Peek, body.X, low, 5, true), new(Pose.Peek, body.X, here.Y, 0, true)], here.Window));
        }

        if (options.Count == 0) return null;
        // By kind first, or many open windows would mean nothing but jumping. Climbing is seldom possible, so it goes first when it is.
        var kinds = options.Select(o => o.Kind).Distinct().SelectMany(k => Enumerable.Repeat(k, k == Kind.Climb ? 3 : 1)).ToList();
        var kind = kinds[random.Next(kinds.Count)];
        var chosen = options.Where(o => o.Kind == kind).ToList();
        var pick = chosen[random.Next(chosen.Count)];
        return (pick.Legs, pick.Target);
    }
}
