// Run with: dotnet run --project desktop/Remy.Tests
// Add "-- --live" to also check hiding on the real desktop (10 seconds), "-- --live-screens [folder]" for
// a second monitor and getting off buttons (45 seconds), "-- --live-play [folder]" for
// watching, chasing and carrying (about a minute), or "-- --live-windows [folder]" to
// check life on a real window instead (about a minute; pictures of that window go to the folder).
using System.Drawing;
using System.IO;
using Remy;
using Shortcut = Remy.Shortcut;

// A plain window in its own process, because Remy ignores windows of its own process.
if (args is ["--window", ..])
{
    var show = new Thread(() => new System.Windows.Application().Run(new System.Windows.Window
    {
        Title = "Remy test window", WindowStartupLocation = System.Windows.WindowStartupLocation.Manual,
        ShowActivated = false, Topmost = true, Background = System.Windows.Media.Brushes.LightSteelBlue,
    }));
    show.SetApartmentState(ApartmentState.STA);
    show.Start();
    show.Join();
    return 0;
}

int failed = 0;
void Check(string name, bool ok)
{
    Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {name}");
    if (!ok) failed++;
}

var area = new Rectangle(0, 0, 1920, 1128);
Point Keep(int x, int y, Rectangle where) => Motion.KeepInside(new Rectangle(x, y, 192, 208), where);

Check("inside position is unchanged", Keep(500, 300, area) == new Point(500, 300));
Check("past the bottom right is pulled back", Keep(5000, 5000, area) == new Point(1728, 920));
Check("past the top left is pulled back", Keep(-50, -50, area) == new Point(0, 0));
Check("a monitor left of the main one works", Keep(-5000, 40, new Rectangle(-1920, 0, 1920, 1080)) == new Point(-1920, 40));
Check("an area smaller than the pet keeps its top left visible", Keep(90, 90, new Rectangle(10, 20, 100, 100)) == new Point(10, 20));

double y = 0, speed = 0, previous = -1;
int frames = 0;
bool downwards = true;
while (y < 920 && frames < 1000)
{
    (y, speed) = Motion.Fall(y, speed, 1 / 60.0, 920);
    downwards &= y > previous;
    previous = y;
    frames++;
}
Check("a fall always moves down", downwards);
Check("a fall lands exactly on the floor and stops", y == 920 && speed == 0);
Check("a full-screen fall takes 0.5 to 1.5 seconds", frames is > 30 and < 90);
Check("a five second stall is not one huge jump", Motion.Fall(0, 0, 5, 100000).Y < 10);
Check("resting on the floor stays there", Motion.Fall(920, 0, 1 / 60.0, 920) == (920, 0));

var bubble = new Size(200, 60);
Check("the bubble sits above, centred", Motion.BubbleSpot(new(500, 500, 192, 208), bubble, area) == new Point(496, 440));
Check("the bubble stays on screen in the corner", Motion.BubbleSpot(new(1728, 920, 192, 208), bubble, area) == new Point(1720, 860));
Check("no room above: beside, on the roomier side",
    Motion.BubbleSpot(new(100, 0, 192, 208), bubble, area) == new Point(292, 0) &&
    Motion.BubbleSpot(new(1700, 0, 192, 208), bubble, area) == new Point(1500, 0));

// Windows
var pet = new Size(192, 208);
AppWindow Win(int id, int x, int y, int w, int h) => new(id, new Rectangle(x, y, w, h));
Desk On(params AppWindow[] windows) => new(windows, [area], pet);
string Edges(Desk desk) => string.Join(" ", desk.Surfaces.Where(s => s.Window != 0).Select(s => $"{s.Window}:{s.Left}-{s.Right}@{s.Y}"));

Check("an open window's whole top edge can be used", Edges(On(Win(1, 300, 400, 800, 500))) == "1:300-1100@400");
Check("a window in front hides part of an edge", Edges(On(Win(1, 200, 300, 300, 400), Win(2, 300, 400, 800, 500))) == "1:200-500@300 2:500-1100@400");
Check("a window in the middle splits an edge", Edges(On(Win(1, 600, 300, 200, 400), Win(2, 300, 400, 800, 500))) == "1:600-800@300 2:300-600@400 2:800-1100@400");
Check("a window behind hides nothing", Edges(On(Win(2, 300, 400, 800, 500), Win(1, 200, 300, 1000, 700))).StartsWith("2:300-1100@400"));
Check("a gap too narrow for Remy is left out", Edges(On(Win(1, 400, 300, 700, 400), Win(2, 300, 400, 800, 500))) == "1:400-1100@300");
Check("a maximised window has no edge and hides those behind", Edges(On(Win(1, 0, 0, 1920, 1128), Win(2, 300, 400, 800, 500))) == "");
Check("a window half off screen is cut at the screen's side", Edges(On(Win(1, -400, 400, 800, 500))) == "1:0-400@400");
Check("a window off screen has no edge", Edges(On(Win(1, 3000, 400, 800, 500), Win(2, 300, 1200, 800, 500))) == "");
Check("each screen gets its own part and its own floor", new Desk([Win(1, 1500, 400, 900, 300)], [area, new(1920, 0, 1440, 860)], pet).Surfaces
    .SequenceEqual([new(1, 1500, 1920, 400), new(1, 1920, 2400, 400), new(0, 0, 1920, 1128), new(0, 1920, 3360, 860)]));
Check("standing on a window's own buttons corner covers nothing", !On(Win(1, 300, 400, 800, 500)).CoversButtons(1000, 400));
Check("standing in front of another window's buttons is noticed", On(Win(1, 300, 400, 800, 500), Win(2, 200, 330, 900, 500)).CoversButtons(1000, 400));
Check("buttons that are hidden do not count", !On(Win(1, 300, 200, 800, 700), Win(2, 200, 330, 850, 500)).CoversButtons(1000, 560));

bool lands = true;
foreach (var (tx, ty) in new[] { (900.0, 1128.0), (700.0, 800.0), (300.0, 1128.0), (500.0, 400.0) })
{
    var from = (X: 500.0, Y: 1000.0);
    double jumpTime = Motion.Leap(from, (tx, ty), 0).Total;
    var (sx, sy, _) = Motion.Leap(from, (tx, ty), 0);
    var (ex, ey, _) = Motion.Leap(from, (tx, ty), jumpTime - 1e-6);
    lands &= Math.Abs(sx - from.X) + Math.Abs(sy - from.Y) < 0.1 && Math.Abs(ex - tx) + Math.Abs(ey - ty) < 0.1 && Motion.Leap(from, (tx, ty), 99) == (tx, ty, jumpTime);
}
Check("jumps up, down and sideways start and land where intended", lands);

void Rest(Body b) { for (int i = 0; i < 6000 && b.IsMoving; i++) b.Step(1 / 60.0); }
Body Standing(double x, double y, Desk desk) { var b = new Body(); b.Drop(x, y, desk); Rest(b); return b; }
(double, double, IntPtr) At(Body b) => (b.X, b.Y, b.Ground);

var one = On(Win(1, 300, 600, 800, 500));
Check("dropped above a window, Remy lands on it", At(Standing(700, 300, one)) == (700, 600, 1));
Check("dropped beside it, Remy lands on the floor", At(Standing(150, 300, one)) == (150, 1128, 0));
var rider = Standing(700, 300, one);
rider.See(On(Win(1, 350, 550, 800, 500)));
Check("Remy rides along when its window moves", !rider.IsMoving && At(rider) == (750, 550, 1));
rider.See(On(Win(1, 350, 550, 300, 500)));
Check("a window that shrinks away drops Remy", rider.IsMoving);
Rest(rider);
Check("and it lands on the floor", At(rider) == (750, 1128, 0));
foreach (var (what, after) in new[] { ("closed", On()), ("maximised", On(Win(1, 0, 0, 1920, 1128))), ("covered", On(Win(2, 200, 500, 1000, 600), Win(1, 300, 600, 800, 500))) })
{
    var b = Standing(700, 300, one);
    b.See(after);
    Rest(b);
    Check($"Remy falls to the floor when its window is {what}", At(b) == (700, 1128, 0));
}
var carried = Standing(1000, 300, one);
carried.See(On(Win(1, 1500, 600, 800, 500)));
Rest(carried);
Check("a window dragged half off screen leaves Remy on the part that shows", At(carried) == (1920, 600, 1));
var peeker = Standing(700, 300, one);
peeker.Go([new(Pose.Curious, 700, 704, 5, true)], 1);
peeker.Step(0.05);
peeker.Step(0.05);
bool wasBehind = peeker.Behind && peeker.Y > 600;
peeker.See(On(Win(1, 310, 600, 800, 500)));
Check("moving the window ends a peek back on its edge", wasBehind && !peeker.Behind && At(peeker) == (710, 600, 1));

var walker = Standing(300, 1128, On());
walker.Go([new(Pose.RunRight, 1500, 1128), new(Pose.RunRight, 1300, 1128)], 0);
bool longWalk = walker.Pose == Pose.AllFours;
while (walker.X < 1500) walker.Step(1 / 60.0);
Check("a long walk is on all fours, a short one on two legs", longWalk && walker.Pose == Pose.RunRight);
Rest(walker);
Check("both end where they should", At(walker) == (1300, 1128, 0) && walker.Pose is null);

var hunter = Standing(300, 1128, one);
bool ran = hunter.Follow(900) && hunter.Pose == Pose.AllFours && !hunter.FacesLeft;
for (int i = 0; i < 60; i++) { hunter.Step(1 / 60.0); hunter.Follow(100); }
Check("a chase turns around with the cursor", ran && hunter.FacesLeft);
hunter.Follow(-500);
Rest(hunter);
Check("a chase stops at the end of the surface", At(hunter) == (96, 1128, 0) && !hunter.Follow(-500));
var diver = Standing(700, 300, one);
Check("a fall knows how far it was", diver.LastDrop == 300);
diver.Go([new(Pose.Jump, 150, 1128)], 0);
Rest(diver);
Check("a jump is not a fall", diver.LastDrop == 0);
Check("being picked up works from every pose but sleeping and waking", Enum.GetValues<Pose>().All(p => Clip.Allows(p, Pose.Scruff) == p is not (Pose.Sleep or Pose.Wake)));
var faller = new Behaviour(new Animator(), new Random(1));
var landings = Enumerable.Range(0, 400).Select(_ => faller.Land(700, 852)).ToList();
Check("a drop from the top mostly lands on all fours and sometimes hurts", landings.Count(l => l[0].Pose == Pose.Ouch && l[0].Bubble is not null) is > 60 and < 140 && landings.All(l => l[0].Pose is Pose.Ouch or Pose.Land));
Check("a small drop is nothing special", faller.Land(300, 852) is []);
var met = Enumerable.Range(0, 3600).Where(s => faller.WantsToMeet(TimeSpan.FromSeconds(s))).ToList();
Check($"being startled stays rare ({met.Count} an hour)", met.Count is > 20 and <= 40 && met.Zip(met.Skip(1)).All(k => k.Second - k.First >= 90));
var keen = Enumerable.Range(0, 3600).Where(s => faller.WantsToChase(TimeSpan.FromSeconds(s))).ToList();
Check($"chases stay rare even when the cursor teases ({keen.Count} an hour)", keen.Count is > 60 and <= 120 && keen.Zip(keen.Skip(1)).All(k => k.Second - k.First >= 30));

// A long life among windows that keep opening, moving and closing.
int trips = 0, bad = 0, climbs = 0, peeks = 0, hides = 0, onWindow = 0;
for (int seed = 0; seed < 40; seed++)
{
    var dice = new Random(seed);
    var open = new List<AppWindow>();
    int id = 1;
    Rectangle[] screens = [area, new(1920, 0, 1440, 860)];
    Desk Now() => new([.. open], screens, pet);
    var b = Standing(1800, 1128, Now());
    for (int turn = 0; turn < 200; turn++)
    {
        var desk = Now();
        b.See(desk);
        Rest(b);
        if (Roam.Plan(b, desk, pet, dice, true, []) is { } trip)
        {
            trips++;
            climbs += trip.Legs.Any(l => l.Pose == Pose.Climb) ? 1 : 0;
            hides += trip.Legs.Any(l => l.X == 0 || l.X == 3360) ? 1 : 0;
            if (trip.Legs.Any(l => l.Pose == Pose.Peek && !l.Behind && l.X == 1920)) bad++;
            peeks += trip.Legs.Any(l => l.Behind) ? 1 : 0;
            var goal = trip.Legs[^1];
            if (!trip.Legs[0].Behind && desk.CoversButtons(goal.X, goal.Y)) bad++;
            b.Go(trip.Legs, trip.Target);
            // Half of the trips are disturbed on the way.
            for (int i = dice.Next(2) == 0 ? dice.Next(200) : 6000; i > 0 && b.IsMoving; i--) b.Step(1 / 60.0);
            if (!b.IsMoving && (b.X, b.Y) != (goal.X, goal.Y)) { bad++; Console.WriteLine($"  missed: at {At(b)}, meant {goal}, target {trip.Target}"); }
        }
        if (open.Count < 6) open.Insert(0, new(id++, new Rectangle(dice.Next(-300, 3200), dice.Next(-50, 1100), dice.Next(200, 1400), dice.Next(100, 900))));
        int k = dice.Next(open.Count);
        if (dice.Next(3) == 0) open.RemoveAt(k);
        else if (dice.Next(2) == 0) open[k] = open[k] with { Bounds = open[k].Bounds with { X = open[k].Bounds.X + dice.Next(-400, 400), Y = open[k].Bounds.Y + dice.Next(-200, 200) } };
        desk = Now();
        b.See(desk);
        Rest(b);
        if (b.IsMoving || desk.Under(b.X, b.Y) is not { } s || s.Window != b.Ground || !screens.Any(a => b.X >= a.Left && b.X <= a.Right && b.Y > a.Top && b.Y <= a.Bottom)) { bad++; Console.WriteLine($"  lost: at {At(b)}, over {desk.Under(b.X, b.Y)}"); }
        if (b.Ground != 0) onWindow++;
    }
}
Check($"{trips} trips ({climbs} climbs, {peeks} peeks, {hides} corners, {onWindow} rests on windows): never floats, gets lost, or stops on buttons", bad == 0 && climbs > 20 && peeks > 100 && hides > 100 && onWindow > 1000);

bool stays = true, touched = false, reaches = true;
Rectangle[] icons = [new(900, 1128, 44, 72), new(2500, 860, 44, 48)];
int down = 0;
var stairs = On(Win(1, 300, 900, 500, 200), Win(2, 700, 600, 600, 500), Win(3, 1400, 300, 400, 800));
for (int seed = 0; seed < 300; seed++)
{
    if (Roam.Plan(Standing(1000, 1128, stairs), stairs, pet, new Random(seed), false, icons) is { } onFloor && onFloor.Legs is not [{ Pose: Pose.RunRight, Y: 1128, X: >= 96 and <= 1824 }]) stays = false;
    if (Roam.Plan(Standing(500, 700, stairs), stairs, pet, new Random(seed), false, icons) is { } leave && leave.Legs[^1].Y == 1128) down++;
    if (Roam.Plan(Standing(1000, 1128, stairs), stairs, pet, new Random(seed), true, icons) is { } curious && curious.Legs[^1] is { Pose: Pose.Touch } touch)
    {
        touched = true;
        // Beside the icon on this screen, never the one on the other.
        reaches &= touch.Y == 1128 && touch.X is > 922 and < 1000;
    }
}
Check("while the user works, Remy only walks along the bottom", stays);
Check("while the user works, Remy comes down from a window", down == 300);
Check("when the PC is quiet, Remy goes to touch a taskbar icon on its own screen", touched && reaches);

// States
var poses = Enum.GetValues<Pose>();
bool Reaches(Pose from, Pose to)
{
    var seen = new HashSet<Pose> { from };
    var queue = new Queue<Pose>(seen);
    while (queue.TryDequeue(out var pose))
        foreach (var next in Clip.All[pose].Next)
            if (seen.Add(next)) queue.Enqueue(next);
    return seen.Contains(to);
}
void Finish(Animator a) { for (int i = 0; i < 200; i++) a.Advance(); }

Check("every pose has a clip with valid frame times", poses.All(p => Clip.All[p].FrameMs is { Length: > 0 } ms && ms.All(t => t > 0)));
Check("every pose can be entered from idle and left again", poses.All(p => Reaches(Pose.Idle, p) && Reaches(p, Pose.Idle)));

var asleep = new Animator(new Step(Pose.Sleep, 0));
Finish(asleep);
Check("an endless pose never ends by itself", asleep.Pose == Pose.Sleep);
Check("sleep refuses to jump straight to speaking", !asleep.Play(new Step(Pose.Speak)) && asleep.Pose == Pose.Sleep);
Check("sleep can wake", asleep.Play(new Step(Pose.Wake)) && asleep.Pose == Pose.Wake);
asleep.Advance();
Check("waking cannot be cut short", !asleep.Play(new Step(Pose.Idle)) && asleep is { Pose: Pose.Wake, Frame: 1 });
Finish(asleep);
Check("a finished pose returns to idle", asleep.Pose == Pose.Idle);

var idle = new Animator();
Check("a chain with one bad link is refused whole", !idle.Play(new Step(Pose.Think), new Step(Pose.Climb)) && idle.Pose == Pose.Idle);
Check("a chain may not strand Remy asleep", !idle.Play(new Step(Pose.Sleep, 2)));
Check("nothing may follow an endless step", !idle.Play(new Step(Pose.Think, 0), new Step(Pose.Speak)));
Check("an empty request is refused", !idle.Play());
var startled = new Animator();
startled.Play(new Step(Pose.Touch, From: 4));
bool atOnce = startled.Frame == 4;
startled.Advance();
startled.Advance();
Check("a step can start partway, and still ends in idle", atOnce && startled.IsResting);

// Wake-up
var noon = new DateTime(2026, 12, 29, 12, 0, 0);
var waking = new Animator(WakeUp.Steps(noon));
var story = new List<string>();
int total = 0;
while (waking.Pose != Pose.Idle && total < 60000)
{
    string now = $"{waking.Pose}:{waking.Bubble}";
    if (story.LastOrDefault() != now) story.Add(now);
    total += waking.FrameMs;
    waking.Advance();
}
Check("wake-up: sleep, bubble, pop, wake, greet",
    story.SequenceEqual(["Sleep:", "Sleep:z z z", "Sleep:", "Wake:", $"Speak:{WakeUp.Greeting(noon)}"]));
Check($"wake-up takes 10 to 20 seconds ({total / 1000.0} s)", total is > 10000 and < 20000);

var early = new Animator(WakeUp.Steps(noon));
early.Advance();
Check("waking early drops the rest of the script", early.Play(new Step(Pose.Wake)) && early.Bubble is null);
Finish(early);
Check("and ends in idle, with no late greeting", early is { Pose: Pose.Idle, Bubble: null });

Check("no greeting repeats on consecutive days, at any hour, for two years", Enumerable.Range(0, 731 * 24)
    .All(h => WakeUp.Greeting(noon.AddHours(h)) != WakeUp.Greeting(noon.AddHours(h + 24))));

// Behaviour
var typing = new Signals(TimeSpan.Zero, 0.1, false);
var away = new Signals(TimeSpan.FromMinutes(10), 0.05, false);

// Plays out the given signals second by second and returns every activity started.
List<(TimeSpan At, Pose Pose, bool Active, bool Busy)> Live(int seed, TimeSpan length, Func<TimeSpan, Signals> world, out TimeSpan longestStill)
{
    var body = new Animator();
    var mind = new Behaviour(body, new Random(seed));
    var log = new List<(TimeSpan, Pose, bool, bool)>();
    TimeSpan frameEnds = TimeSpan.FromMilliseconds(body.FrameMs), still = default, longest = default;
    for (var t = TimeSpan.Zero; t < length; t += TimeSpan.FromSeconds(2))
    {
        while (frameEnds <= t)
        {
            body.Advance();
            frameEnds += TimeSpan.FromMilliseconds(body.FrameMs);
        }
        if (mind.Update(t, world(t)))
        {
            log.Add((t, body.Pose, mind.IsActive, mind.IsBusy));
            frameEnds = t + TimeSpan.FromMilliseconds(body.FrameMs);
        }
        still = body.IsResting ? still + TimeSpan.FromSeconds(2) : default;
        if (still > longest) longest = still;
    }
    longestStill = longest;
    return log;
}

// Forty minutes of work, twenty away, and a heavy job for ten minutes every third hour.
Signals Day(TimeSpan t) => t.Minutes >= 40 ? away : t.Hours % 3 == 0 && t.Minutes < 10 ? typing with { Cpu = 0.95 } : typing;
bool repeats = false, tooSoon = false, napWhileActive = false, focusWhileCalm = false;
var seen = new HashSet<Pose>();
var stillest = TimeSpan.Zero;
for (int seed = 0; seed < 20; seed++)
{
    var day = Live(seed, TimeSpan.FromHours(24), Day, out var still);
    if (still > stillest) stillest = still;
    repeats |= day.Zip(day.Skip(1)).Any(p => p.First.Pose == p.Second.Pose);
    foreach (var a in Behaviour.Activities)
    {
        var starts = day.Where(d => d.Pose == a.Pose).Select(d => d.At).ToList();
        tooSoon |= starts.Zip(starts.Skip(1)).Any(p => p.Second - p.First < a.Cooldown);
    }
    napWhileActive |= day.Any(d => d.Pose == Pose.Sleep && d.Active);
    focusWhileCalm |= day.Any(d => d.Pose == Pose.Focus && !d.Busy);
    seen.UnionWith(day.Select(d => d.Pose));
}
Check("20 simulated days: nothing repeats back to back", !repeats);
Check("20 simulated days: every cooldown is respected", !tooSoon);
Check("20 simulated days: every activity happens", Behaviour.Activities.All(a => seen.Contains(a.Pose)));
Check("20 simulated days: naps only start when the PC is quiet", !napWhileActive);
Check("20 simulated days: focus only when the PC is busy", !focusWhileCalm);
Check($"20 simulated days: never stuck (longest rest {stillest.TotalMinutes:F1} min)", stillest < TimeSpan.FromMinutes(6));
Check("every activity can really be played from idle", Behaviour.Activities.All(a => new Animator().Play(a.Steps)));

var modes = new Behaviour(new Animator(), new Random(1));
var clock = TimeSpan.Zero;
void Feel(Signals signals, int seconds)
{
    for (int i = 0; i < seconds; i += 2) modes.Update(clock += TimeSpan.FromSeconds(2), signals);
}
Feel(away, 60);
Check("a quiet computer is idle", modes is { IsActive: false, IsBusy: false });
Feel(away with { Cpu = 1 }, 6);
Check("a six second CPU spike changes nothing", modes is { IsActive: false, IsBusy: false });
Feel(away, 60);
Feel(away with { Cpu = 1 }, 60);
Check("a minute of heavy work is busy", modes is { IsActive: true, IsBusy: true });
Feel(away with { Cpu = 0.45 }, 60);
Check("busy does not flicker at a middling load", modes.IsBusy);
Feel(away, 60);
Check("then it calms down", modes is { IsActive: false, IsBusy: false });
Feel(typing, 2);
Check("one key press makes it active", modes.IsActive);

clock += TimeSpan.FromHours(3);
Feel(away with { Cpu = 1 }, 2);
Check("one busy reading after hours hidden changes nothing", !modes.IsBusy);

var napper = new Animator(new Step(Pose.Sleep, 0));
var napping = new Behaviour(napper, new Random(1));
Check("one click pats a sleeping Remy, who stays asleep", napping.Click(TimeSpan.FromSeconds(10), 1) is not null && napper.Pose == Pose.Sleep);
Check("two clicks do not wake it", napping.Click(TimeSpan.FromSeconds(11.4), 1) is null && napper.Pose == Pose.Sleep);
Check("clicks more than three seconds apart do not add up", napping.Click(TimeSpan.FromSeconds(13.5), 1) is null && napper.Pose == Pose.Sleep);
Check("three slow clicks wake it", napping.Click(TimeSpan.FromSeconds(14.3), 1) is null && napper.Pose == Pose.Wake);
Check("being woken is twice as fast as waking alone", napper.FrameMs == Clip.All[Pose.Wake].FrameMs[0] / 2);
Check("clicks while waking are ignored", napping.Click(TimeSpan.FromSeconds(15), 1) is null && napper.Pose == Pose.Wake);
Finish(napper);
Check("it ends up awake", napper.IsResting);
Check("a pat while awake gets a giggle", napping.Click(TimeSpan.FromSeconds(30), 1) is not null && napper is { Pose: Pose.Giggle, Frame: 0 });
napper.Advance();
napper.Advance();
Check("another click keeps it laughing, without talking over itself", napping.Click(TimeSpan.FromSeconds(30.3), 2) is null && napper is { Pose: Pose.Giggle, Frame: 1 });
Finish(napper);
Check("and then it calms down", napper.IsResting);
var thinker = new Animator();
thinker.Play(new Step(Pose.Think, 0));
Check("a pat does not interrupt thinking", new Behaviour(thinker, new Random(1)).Click(TimeSpan.Zero, 1) is not null && thinker.Pose == Pose.Think);

Check("the shortcut wakes a sleeping Remy at once", Called(new Step(Pose.Sleep, 0)) is (null, Pose.Wake));
Check("the shortcut leaves a waking Remy alone", Called(new Step(Pose.Wake)) is (null, Pose.Wake));
Check("an awake Remy answers without stopping", Called(new Step(Pose.Think, 0)) is (not null, Pose.Think));
var answers = Enumerable.Range(1, 40).Select(seed =>
{
    var animator = new Animator();
    return (Line: new Behaviour(animator, new Random(seed)).Wake(), animator.Pose);
}).ToList();
Check("a resting Remy answers with a hop, a look or a wave", answers.All(a => a.Line is not null)
    && answers.Select(a => a.Pose).ToHashSet().SetEquals([Pose.Jump, Pose.Curious, Pose.Wave]));
Check("Remy can wave goodbye from any pose but sleeping and waking", Enum.GetValues<Pose>().All(p => Shown(p, b => b.Goodbye(true)).Contains(Pose.Wave) == p is not (Pose.Sleep or Pose.Wake)));
Check("in the air it only says goodbye", Shown(Pose.Jump, b => b.Goodbye(false)).SetEquals([Pose.Jump]));
Check("dropping in ends on its feet, with a wave", Shown(Pose.Jump, b => b.Enter()).SetEquals([Pose.Land, Pose.Idle, Pose.Wave]));
var sleeper = new Animator(new Step(Pose.Sleep, 0));
sleeper.Reset();
Check("a hidden Remy can be reset even from sleep", sleeper.IsResting);
// The poses shown in the 20 frames after this.
HashSet<Pose> Shown(Pose from, Func<Behaviour, string> act)
{
    var animator = new Animator(new Step(from, 0));
    act(new Behaviour(animator, new Random(1)));
    var seen = new HashSet<Pose>();
    for (int i = 0; i < 20; i++, animator.Advance()) seen.Add(animator.Pose);
    return seen;
}
(string?, Pose) Called(Step doing)
{
    var animator = new Animator(doing);
    return (new Behaviour(animator, new Random(1)).Wake(), animator.Pose);
}

// Settings, shortcuts and startup
Check("good shortcuts are accepted, however they are written",
    new[] { "Ctrl+Alt+R", "alt + ctrl + r", "Ctrl+Shift+5", "Ctrl+Alt+Space", "Shift+Alt+F11" }.All(s => Shortcut.Problem(s) is null));
Check("F12 is refused, with or without other keys", new[] { "F12", "Ctrl+Alt+F12", "ctrl+shift+f12" }.All(s => Shortcut.Problem(s)!.Contains("F12")));
Check("Windows-key shortcuts are refused", new[] { "Win+R", "Windows+Ctrl+Alt+R" }.All(s => Shortcut.Problem(s)!.Contains("Windows key")));
Check("shortcuts other apps rely on are refused", new[] { "Ctrl+C", "Alt+F4", "F5" }.All(s => Shortcut.Problem(s)!.Contains("at least two")));
Check("nonsense is refused", new[] { "", " ", "R", "hello", "Ctrl+Alt", "Ctrl+Alt+", "Ctrl+Alt+5000", "+", "Ctrl+Alt+R+T" }.All(s => Shortcut.Problem(s) is not null));
Check("the default settings are valid", new Settings().Problem() is null && new Settings().WakeShortcut == "Ctrl+Alt+R");
Check("one shortcut cannot do two things", new Settings { HideShortcut = "alt+ctrl+r" }.Problem() is not null);

string home = Directory.CreateTempSubdirectory("remy").FullName, saved = Path.Combine(home, "Remy", "settings.json");
try
{
    string[] Backups() => Directory.GetFiles(home, "*damaged*", SearchOption.AllDirectories);
    Check("without a file, the defaults are used", Settings.Load(saved, out var quiet) == new Settings() && quiet is null);
    var chosen = new Settings { WakeShortcut = "Ctrl+Shift+F9", HideShortcut = "Ctrl+Alt+H" };
    chosen.Save(saved);
    chosen.Save(saved);
    Check("settings survive a restart", Settings.Load(saved, out quiet) == chosen && quiet is null && Backups().Length == 0);
    Check("the file is readable", File.ReadAllText(saved).Contains("\"Ctrl+Shift+F9\""));
    File.WriteAllText(saved, "{}");
    Check("a missing setting gets its default", Settings.Load(saved, out quiet) == new Settings() && quiet is null);
    foreach (var broken in new[] { "", "{ \"WakeShortcut\": \"Ctrl", "null", "{ \"WakeShortcut\": null }", "{ \"WakeShortcut\": \"F12\" }" })
    {
        File.WriteAllText(saved, broken);
        var read = Settings.Load(saved, out var notice);
        Check($"a damaged file is backed up and replaced: {broken}", read == new Settings() && notice is not null
            && Backups() is [var backup] && File.ReadAllText(backup) == broken && Settings.Load(saved, out quiet) == read && quiet is null);
        foreach (var old in Backups()) File.Delete(old);
    }
    chosen.Save(saved);
    using (File.Open(saved, FileMode.Open, FileAccess.Read, FileShare.None))
        Check("a file in use is not treated as damaged", Settings.Load(saved, out var notice) == new Settings() && notice is not null);
    Check("and keeps its contents", Settings.Load(saved, out _) == chosen && Backups().Length == 0);
}
finally { Directory.Delete(home, true); }

// A key of its own, so the real Run list is left alone.
const string testKey = @"Software\Remy.Tests";
try
{
    Check("starting with Windows is off at first", !Startup.IsOn(testKey));
    Startup.Set(true, testKey);
    using (var run = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(testKey)!)
        Check("on: the entry is a quoted path to a real Remy.exe", Startup.IsOn(testKey) && run.GetValue("Remy") is string entry
            && entry.StartsWith('"') && entry.EndsWith("Remy.exe\"") && File.Exists(entry.Trim('"')));
    Startup.Set(false, testKey);
    Startup.Set(false, testKey);
    Check("off: the entry is gone", !Startup.IsOn(testKey));
}
finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(testKey, false); }

var keyboard = new Thread(() =>
{
    const string rare = "Ctrl+Alt+Shift+F23";
    using var ours = new Hotkeys(() => { }, () => { });
    using (var theirs = new Hotkeys(() => { }))
    {
        Check("a free shortcut is accepted", theirs.Set(rare) is null);
        Check("a shortcut in use is named in the message", ours.Set("", rare) is { } taken && taken.Contains("Another app already uses " + rare));
    }
    Check("it is free again once the other app closes", ours.Set("", rare) is null);
    Check("setting the same shortcut again is fine", ours.Set(rare, "") is null);
    Check("two shortcuts can be swapped", ours.Set(rare, "Ctrl+Alt+Shift+F22") is null && ours.Set("Ctrl+Alt+Shift+F22", rare) is null);
});
keyboard.SetApartmentState(ApartmentState.STA);
keyboard.Start();
keyboard.Join();

var reading = new SignalReader();
Thread.Sleep(300);
var real = reading.Read(area);
Check($"this PC's signals are readable (CPU {real.Cpu:P0}, last input {real.SinceInput.TotalSeconds:F0} s ago)", real.Cpu is > 0 and <= 1);

// Sprites
string folder = Directory.CreateTempSubdirectory("remy").FullName;
try
{
    void Save(string name, int width)
    {
        var image = System.Windows.Media.Imaging.BitmapSource.Create(width, Sprites.CellHeight, 96, 96,
            System.Windows.Media.PixelFormats.Bgra32, null, new byte[width * 4 * Sprites.CellHeight], width * 4);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
        using var file = File.Create(Path.Combine(folder, name));
        png.Save(file);
    }
    Save("wave.png", 4 * Sprites.CellWidth);
    var sprites = Sprites.Load(folder);
    Check("a pose with art uses it; the rest get test frames",
        sprites[Pose.Wave][0] is System.Windows.Media.Imaging.CroppedBitmap && sprites[Pose.Idle][0] is System.Windows.Media.DrawingImage);
    Check("every pose has all its frames, at the right size", poses.All(p =>
        sprites[p].Length == Clip.All[p].FrameMs.Length && sprites[p].All(f =>
            f is System.Windows.Media.Imaging.BitmapSource b ? (b.PixelWidth, b.PixelHeight) == (192, 208) : (f.Width, f.Height) == (192, 208))));
    Save("hang.png", 4 * Sprites.WideCell);
    Check("long poses can have wider cells", Sprites.Load(folder)[Pose.Hang].All(f => ((System.Windows.Media.Imaging.CroppedBitmap)f).PixelWidth == Sprites.WideCell));
    Check("the app has art for every pose", poses.All(p => File.Exists(Path.Combine(AppContext.BaseDirectory, "Sprites", Clip.All[p].File + ".png"))) && Sprites.Load(Path.Combine(AppContext.BaseDirectory, "Sprites")).Count == poses.Length);
    // A new name, because WPF caches images by path.
    Save("climb.png", 500);
    string error = "";
    try { Sprites.Load(folder); } catch (InvalidDataException e) { error = e.Message; }
    Check("wrongly sized art is reported by name and size", error.Contains("climb.png") && error.Contains("1152x208"));
}
finally { Directory.Delete(folder, true); }

if (args is ["--live"])
{
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            var pet = new PetWindow();
            pet.Show();
            bool Bubble() => app.Windows.OfType<BubbleWindow>().Any(b => b.IsVisible);
            await Task.Delay(3500);
            Check("live: the sleep bubble shows", Bubble());
            pet.Hide();
            Check("live: hiding also hides the bubble", !pet.IsVisible && !Bubble());
            await Task.Delay(5000);
            Check("live: the bubble stays hidden", !Bubble());
            pet.Show();
            // Without a real pause, the sleep bubble would be over by now.
            Check("live: showing carries on where it stopped", pet.IsVisible && Bubble());
            pet.ToggleVisible();
            pet.ToggleVisible();
            Check("live: asked twice, Remy hides at once", !pet.IsVisible && pet.HiddenByUser);
            int floor = pet.Pet.Top;
            // Records where Remy is and what it does, for a while.
            async Task<List<(Pose Pose, int Top, bool Visible)>> Watch(int ms)
            {
                var seen = new List<(Pose, int, bool)>();
                for (long end = Environment.TickCount64 + ms; Environment.TickCount64 < end; await Task.Delay(15)) seen.Add((pet.Showing, pet.Pet.Top, pet.IsVisible));
                return seen;
            }
            pet.Wake();
            int top = pet.Pet.Top;
            var entrance = await Watch(3500);
            Check($"live: called back, Remy drops in from the top ({top} to {entrance[^1].Top}), lands and waves", top < floor - 200 && entrance.Any(e => e.Top > top + 100)
                && new[] { Pose.Jump, Pose.Land, Pose.Wave }.All(p => entrance.Any(e => e.Pose == p)) && !entrance.Any(e => e.Pose == Pose.Ouch));
            pet.ToggleVisible();
            var goodbye = await Watch(1800);
            Check("live: hiding waves goodbye first", goodbye.Any(g => g is { Visible: true, Pose: Pose.Wave }) && !goodbye[^1].Visible);
            pet.ToggleVisible();
            await Task.Delay(3500);
            pet.ToggleVisible();
            await Task.Delay(300);
            pet.Wake();
            Check("live: called during the goodbye, Remy stays", !pet.HiddenByUser && (await Watch(1800)).All(s => s.Visible));
            await Task.Delay(1500);
            var before = pet.Pet;
            pet.Start([new(Pose.Jump, pet.Body.X, pet.Body.Y)], pet.Body.Ground);
            var hop = await Watch(1500);
            Check($"live: a hop goes up {before.Top - hop.Min(h => h.Top)} px and comes back", hop.Min(h => h.Top) < before.Top - 10 && pet.Pet.X == before.X && Math.Abs(pet.Body.Y - (before.Bottom)) < 60);
            pet.Close();
            Check("live: closing leaves no window behind", app.Windows.Count == 0);
            app.Shutdown();
        };
        app.Run();
    });
    ui.SetApartmentState(ApartmentState.STA);
    ui.Start();
    ui.Join();
}

// A trip to every monitor, whatever its scaling, and standing in the way of a window's buttons.
if (args is ["--live-screens", ..])
{
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--window"))!;
            var mouse = new Point(-9999, -9999);
            var p = new PetWindow { Pointer = () => mouse };
            try
            {
                async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms && !done(); i += 20) await Task.Delay(20); return done(); }
                p.Show();
                while (child.MainWindowHandle == 0) { await Task.Delay(100); child.Refresh(); }
                Native.ShowWindow(child.MainWindowHandle, 7);
                await Until(() => p.Showing == Pose.Idle, 26000);

                var home = System.Windows.Forms.Screen.PrimaryScreen!;
                foreach (var to in System.Windows.Forms.Screen.AllScreens.OrderBy(s => s.Primary))
                {
                    var area = to.WorkingArea;
                    p.PickUp(Pose.Hold);
                    mouse = new(area.X + area.Width / 2, area.Bottom - 300);
                    await Task.Delay(700);
                    p.LetGo();
                    await Until(() => !p.Body.IsMoving, 4000);
                    await Task.Delay(500);
                    var scale = System.Windows.Media.VisualTreeHelper.GetDpi(p).DpiScaleX;
                    var box = p.Pet;
                    var under = new Desk(WindowTracker.Read(), [.. System.Windows.Forms.Screen.AllScreens.Select(s => s.WorkingArea)], box.Size).Under(p.Body.X, p.Body.Y);
                    Check($"live: on {to.Bounds.Width}x{to.Bounds.Height} at {scale:P0} Remy is {box.Width}x{box.Height} and stands on something",
                        to.Bounds.Contains(box.X + box.Width / 2, box.Y + box.Height / 2) && Math.Abs(box.Width - 128 * scale) <= 2 && under is not null
                        // The sitting pose hangs lower on purpose.
                        && box.Bottom - p.Body.Y is >= 0 and var low && low <= (p.Showing == Pose.Sit ? 48 : 6) * scale);
                    if (args.Length > 1)
                    {
                        using var shot = new Bitmap(500, 420);
                        using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(p.Pet.X - 150, p.Pet.Y - 150, 0, 0, shot.Size);
                        shot.Save(Path.Combine(args[1], $"Screen{to.Bounds.Width}.png"));
                    }
                }

                // A window low on the screen, with its buttons right behind Remy.
                var floor = home.WorkingArea;
                mouse = new(-9999, -9999);
                await Until(() => p.Showing == Pose.Idle, 13000);
                Native.ShowWindow(child.MainWindowHandle, 4);
                Native.SetWindowPos(child.MainWindowHandle, 0, floor.X - 200, floor.Bottom - 90, 700, 400, 0x14);
                await Task.Delay(300);
                p.Settle(floor.X + 440, floor.Bottom);
                bool InWay() => new Desk(WindowTracker.Read(), [floor], p.Pet.Size).CoversButtons(p.Body.X, p.Body.Y);
                bool blocked = InWay();
                var since = DateTime.Now;
                bool left = await Until(() => !InWay() && !p.Body.IsMoving, 25000);
                Check($"live: Remy gets off a window's buttons by itself ({(DateTime.Now - since).TotalSeconds:F0} s)", blocked && left);
            }
            catch (Exception e) { Check($"live: no error ({e})", false); }
            finally { if (!child.HasExited) child.Kill(); p.Close(); app.Shutdown(); }
        };
        app.Run();
    });
    ui.SetApartmentState(ApartmentState.STA);
    ui.Start();
    ui.Join();
}

// Being watched, chased and carried, with a pretend cursor so the real one stays free.
if (args is ["--live-play", ..])
{
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            var p = new PetWindow();
            try
            {
                var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                var mouse = new Point(screen.Left, screen.Top);
                p.Pointer = () => mouse;
                p.Show();
                void Snap(string name)
                {
                    if (args.Length < 2) return;
                    using var shot = new Bitmap(p.Pet.Width + 140, p.Pet.Height + 100);
                    using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(p.Pet.X - 70, p.Pet.Y - 80, 0, 0, shot.Size);
                    shot.Save(Path.Combine(args[1], name + ".png"));
                }
                async Task<bool> Until(Func<bool> done, int ms) { for (int i = 0; i < ms && !done(); i += 20) await Task.Delay(20); return done(); }

                Check("live: the wake-up ends", await Until(() => p.Showing == Pose.Idle, 26000));
                Check("live: the eyes rest while the cursor is far", !p.IsGazing);
                foreach (var (name, dx, dy) in new[] { ("GazeLeft", -150, 0), ("GazeUp", 60, -200) })
                {
                    mouse = new(p.Pet.X + 60 + dx, p.Pet.Y + 50 + dy);
                    // It may choose to chase; that is fine, but then there is nothing to photograph.
                    if (await Until(() => p.IsGazing, 1500)) { await Task.Delay(400); Snap(name); }
                }
                Check("live: the eyes follow a near cursor, or Remy chases it", p.IsGazing || p.Body.IsMoving || p.Showing == Pose.Touch);

                await Until(() => !p.Body.IsMoving && p.Showing == Pose.Idle, 9000);
                // Teases Remy until it goes for it; one time in two it does.
                double start = p.Body.X;
                for (int tease = 0; tease < 12 && !p.Body.IsMoving; tease++)
                {
                    await Until(() => p.Showing == Pose.Idle, 5000);
                    start = p.Body.X;
                    mouse = new(p.Pet.X - p.Pet.Width, p.Pet.Y + 60);
                    await Task.Delay(300);
                    mouse = new(screen.Left + 100, screen.Bottom - 60);
                    await Until(() => p.Body.IsMoving, 300);
                }
                await Task.Delay(700);
                Snap("Chase");
                Check("live: Remy chases the cursor", p.Body.X < start - 60 && p.Body.Pose == Pose.AllFours);
                Check("live: the chase ends", await Until(() => !p.Body.IsMoving, 7000));

                await Until(() => p.Showing == Pose.Idle, 5000);
                mouse = new(p.Pet.X + p.Pet.Width / 2, p.Pet.Y + p.Pet.Height / 2);
                p.StartChase();
                bool jumped = await Until(() => p.Showing == Pose.Touch, 400);
                Check("live: a cursor landing on Remy startles it at once", jumped && p.ShowingFrame == 4);
                Snap("Startled");
                p.Click(1);
                await Task.Delay(250);
                p.Click(2);
                await Task.Delay(180);
                Check("live: a double click makes Remy giggle, even when startled", p.Showing == Pose.Giggle && p.ShowingFrame == 1);
                Snap("Giggle1");
                await Task.Delay(140);
                Snap("Giggle2");
                Check("live: the giggle ends", await Until(() => p.Showing == Pose.Idle, 3000));

                // Both ways of holding once, then more drops until one hurts; one in four does.
                bool sore = false;
                for (int drop = 0; drop < 2 || (drop < 12 && !sore); drop++)
                {
                    var how = drop % 2 == 0 ? Pose.Hold : Pose.Scruff;
                    mouse = new(p.Pet.X + 40, p.Pet.Y + 60);
                    // A column without windows, if there is one, for a long fall.
                    var now = new Desk(WindowTracker.Read(), [screen], p.Pet.Size);
                    int column = Enumerable.Range(1, 40).Select(i => screen.Left + screen.Width * i / 42).FirstOrDefault(x => Enumerable.Range(-6, 13).All(d => now.Below(x + 20 * d, screen.Top) is null or { Window: 0 }), screen.Left + 200);
                    p.PickUp(how);
                    for (int i = 0; i < 60; i++)
                    {
                        mouse = new(mouse.X + (column - mouse.X) / 10, mouse.Y + (screen.Top + 20 - mouse.Y) / 10);
                        await Task.Delay(16);
                        if (i == 14) Snap(how.ToString());
                    }
                    var box = p.Pet;
                    Check($"live: {how} hangs from the cursor", p.Showing == how && mouse.X > box.Left && mouse.X < box.Right && Math.Abs(mouse.Y - box.Top) < 25);
                    p.LetGo();
                    mouse = new(screen.Left, screen.Top);
                    // Any window of the user's in the way makes it a short fall.
                    bool special = await Until(() => p.Showing is Pose.Land or Pose.Ouch || (!p.Body.IsMoving && p.Body.Ground != 0), 4000);
                    Check($"live: dropped from the top, it lands on all fours or gets sore ({p.Showing})", special);
                    sore |= p.Showing == Pose.Ouch;
                    await Task.Delay(120);
                    Snap(p.Showing.ToString());
                    await Until(() => p.Showing == Pose.Idle, 6000);
                }
            }
            catch (Exception e) { Check($"live: no error ({e})", false); }
            finally { p.Close(); app.Shutdown(); }
        };
        app.Run();
    });
    ui.SetApartmentState(ApartmentState.STA);
    ui.Start();
    ui.Join();
}

if (args is ["--live-windows", ..])
{
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            using var child = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--window"))!;
            var p = new PetWindow { Pointer = () => new(-9999, -9999) };
            IntPtr win = 0;
            try
            {
                while (child.MainWindowHandle == 0) { await Task.Delay(100); child.Refresh(); }
                win = child.MainWindowHandle;
                p.Show();
                var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                int left = screen.Left + 500, top = screen.Bottom - 520;
                void Put(int x, int y) => Native.SetWindowPos(win, 0, x, y, 800, 400, 0x14); // No z-order change, no focus.
                Rectangle Seen()
                {
                    // Someone using this PC can minimise the test window.
                    if (Native.IsIconic(win)) { Console.WriteLine("     (the test window was minimised by someone; restored)"); Native.ShowWindow(win, 4); }
                    return WindowTracker.Read().First(w => w.Id == win).Bounds;
                }
                async Task Still() { for (int i = 0; i < 300 && p.Body.IsMoving; i++) await Task.Delay(50); await Task.Delay(100); }
                bool OnIt() { var b = p.Pet; var w = Seen(); return p.Body.Ground == win && Math.Abs(b.Bottom - w.Top) <= 6 && b.Right > w.Left && b.X < w.Right; }

                Put(left, top);
                await Task.Delay(500);
                p.Settle(left + 300, top - 150);
                await Still();
                Check("live: Remy lands on a real window", OnIt());

                int worst = 0;
                for (int i = 1; i <= 60; i++)
                {
                    Put(left + 3 * i, top - i);
                    await Task.Delay(16);
                    worst = Math.Max(worst, Math.Abs(p.Pet.Bottom - Seen().Top));
                }
                await Task.Delay(300);
                Check($"live: Remy rides along while it is dragged (at most {worst} px apart)", OnIt() && worst <= 15);

                Native.ShowWindow(win, 7); // Minimise without focus.
                await Task.Delay(400);
                await Still();
                Check("live: minimising drops Remy", p.Body.Ground != win && !p.Body.IsMoving && screen.Contains(p.Pet.X + 96, p.Pet.Y));
                Native.ShowWindow(win, 4);
                await Task.Delay(500);

                // The wake-up must be over before Remy changes pose for a trip.
                await Task.Delay(18000);
                var poses = new HashSet<Pose>();
                bool lost = false;
                p.Settle(left + 300, Seen().Top - 50);
                await Still();
                var until = DateTime.Now.AddSeconds(30);
                while (DateTime.Now < until)
                {
                    if (!p.Body.IsMoving && p.Showing != Pose.Sit) p.SetOff(true);
                    var pose = p.Body.IsMoving ? p.Body.Pose : p.Showing;
                    if (pose is { } now && poses.Add(now) && args.Length > 1)
                    {
                        await Task.Delay(250);
                        using var shot = new Bitmap(500, 420);
                        using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(p.Pet.X - 150, p.Pet.Y - 100, 0, 0, shot.Size);
                        shot.Save(Path.Combine(args[1], $"{now}.png"));
                    }
                    await Task.Delay(50);
                    var box = p.Pet;
                    lost |= !System.Windows.Forms.Screen.AllScreens.Any(s => Rectangle.Intersect(s.Bounds, box) is var part && part.Width >= box.Width / 2 - 1 && part.Height == box.Height);
                }
                await Still();
                Check($"live: trips keep Remy on screen ({string.Join(", ", poses)})", !lost && poses.Count >= 3);

                p.Settle(Seen().Left + 300, Seen().Top - 50);
                await Still();
                child.Kill();
                await Task.Delay(400);
                await Still();
                Check("live: closing the window drops Remy", p.Body.Ground != win && !p.Body.IsMoving);

                var found = await Task.Run(TaskbarIcons.Read);
                p.Settle(screen.Left + screen.Width / 2, screen.Bottom);
                await Still();
                var bare = new Desk([], [screen], p.Pet.Size);
                var toIcon = Enumerable.Range(0, 200).Select(i => Roam.Plan(p.Body, bare, p.Pet.Size, new Random(i), true, found)).FirstOrDefault(t => t?.Legs[^1].Pose == Pose.Touch);
                Check($"live: {found.Count} taskbar icons found, with a way to one", toIcon is not null);
                if (toIcon is { } visit)
                {
                    for (int i = 0; i < 160 && p.Showing != Pose.Idle; i++) await Task.Delay(50);
                    p.Start(visit.Legs, visit.Target);
                    for (int i = 0; i < 300 && p.Showing != Pose.Touch; i++) await Task.Delay(50);
                    Check("live: Remy touches it", p.Showing == Pose.Touch);
                    await Task.Delay(700);
                    if (args.Length > 1)
                    {
                        using var shot = new Bitmap(500, 420);
                        using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(p.Pet.X - 150, p.Pet.Y - 100, 0, 0, shot.Size);
                        shot.Save(Path.Combine(args[1], "Touch.png"));
                    }
                }
            }
            catch (Exception e) { Check($"live: no error ({(child.HasExited || child.MainWindowHandle == 0 ? "the test window was closed" : $"{e.Message} visible={Native.IsWindowVisible(win)} minimised={Native.IsIconic(win)}")})", false); }
            finally
            {
                if (!child.HasExited) child.Kill();
                p.Close();
                app.Shutdown();
            }
        };
        app.Run();
    });
    ui.SetApartmentState(ApartmentState.STA);
    ui.Start();
    ui.Join();
}

Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} failed.");
return failed;

static class Native
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr window, int how);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsIconic(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
}
