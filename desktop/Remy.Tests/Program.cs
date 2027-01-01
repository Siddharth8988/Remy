// Run with: dotnet run --project desktop/Remy.Tests
// Add "-- --live" to also check hiding and picking Remy up with the real mouse (30 seconds), "-- --live-screens [folder]" for
// a second monitor and getting off buttons (45 seconds), "-- --live-play [folder]" for
// watching, chasing and carrying (about a minute), "-- --live-moods [folder]" for looking at a working
// window, sitting on the taskbar and the pebble (about 45 seconds), "-- --live-alone" to
// log what it chooses by itself (4 minutes), "-- --live-chat [folder]" for the chat with a pretend Ollama
// (under a minute), "-- --live-ollama [folder]" for the real one, which must be stopped when asked (1 minute), "-- --live-tools [folder]" for the tools
// with real windows: it opens Chrome and searches E: (1 minute, "--app <name>" for a second app), or "-- --live-windows [folder]" to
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

var box = new Size(400, 100);
Check("the chat opens beside Remy, on the roomier side, level with its feet",
    Motion.ChatSpot(new(100, 920, 192, 208), box, area) == new Point(368, 1028) && Motion.ChatSpot(new(1700, 500, 192, 208), box, area) == new Point(1224, 608));
Check("near the top of the screen it stays clear of the bubble", Motion.ChatSpot(new(100, 50, 192, 208), box, area) == new Point(368, 258));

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
peeker.Go([new(Pose.Lean, 700, 704, 5, true)], 1);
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
int trips = 0, bad = 0, climbs = 0, peeks = 0, hides = 0, onWindow = 0, looks = 0;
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
        if (Roam.Plan(b, desk, pet, dice, [], watch: turn % 4 == 0 && open.Count > 0 ? open[dice.Next(open.Count)].Id : null, onward: turn % 7 == 1 && b.Ground != 0) is { } trip)
        {
            trips++;
            climbs += trip.Legs.Any(l => l.Pose == Pose.Climb) ? 1 : 0;
            looks += trip.Legs.Any(l => l.Pose == Pose.Lean) ? 1 : 0;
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
Check($"{trips} trips ({climbs} climbs, {peeks} peeks, {hides} corners, {looks} looks around a side, {onWindow} rests on windows): never floats, gets lost, or stops on buttons", bad == 0 && climbs > 20 && peeks > 100 && hides > 100 && looks > 50 && onWindow > 1000);

// Every kind of trip from one spot, over many throws of the dice.
List<(Leg[] Legs, IntPtr Target)> Plans(double x, double y, Desk desk, Rectangle[]? icons = null, IntPtr? watch = null, bool onward = false) =>
    [.. Enumerable.Range(0, 300).Select(seed => Roam.Plan(Standing(x, y, desk), desk, pet, new Random(seed), icons ?? [], watch: watch, onward: onward)).OfType<(Leg[], IntPtr)>()];
bool Does(Leg[] legs, Pose pose) => legs.Any(l => l.Pose == pose);

var stairs = On(Win(1, 300, 900, 500, 200), Win(2, 700, 600, 600, 500), Win(3, 1400, 300, 400, 800));
Rectangle[] icons = [new(900, 1128, 44, 72), new(2500, 860, 44, 48)];
var touches = Plans(1200, 1128, stairs, icons).Where(t => Does(t.Legs, Pose.Tap)).ToList();
// Beside the icon on this screen, never the one on the other.
Check($"Remy often goes to touch a taskbar icon on its own screen ({touches.Count} of 300)", touches.Count > 40 && touches.All(t => t.Legs[^1] is { Y: 1128, X: > 1005 and < 1015 }));
Rectangle[] row = [.. Enumerable.Range(0, 8).Select(i => new Rectangle(600 + i * 66, 1128, 66, 72))];
var reached = Plans(300, 1128, On(), row).Where(t => Does(t.Legs, Pose.Tap)).CountBy(t => t.Legs[^1].X).Select(c => c.Value).ToList();
Check($"it picks any icon, by chance ({string.Join(", ", reached)} times each)", reached.Count == row.Length && reached.Max() < 4 * reached.Min());
var fromWindow = Plans(500, 700, stairs);
Check($"on a window, Remy more often jumps to another window ({fromWindow.Count(t => t.Target is not (0 or 1))} of 300) than down ({fromWindow.Count(t => t.Target == 0)})",
    fromWindow.Count(t => t.Target is not (0 or 1)) > 2 * fromWindow.Count(t => t.Target == 0));
Check("onward goes only from window to window", Plans(500, 700, stairs, onward: true) is { Count: 300 } hops && hops.All(t => t.Target == 2 && Does(t.Legs, Pose.Jump)));
Check("onward gives up when there is no other window", Plans(700, 500, one, onward: true).Count == 0);

var work = On(Win(1, 500, 700, 700, 420));
var looking = Plans(200, 1128, work, watch: 1).Where(t => Does(t.Legs, Pose.Lean)).ToList();
Check("Remy looks at the working window from both sides, behind its edge", looking.Select(t => t.Legs.First(l => l.Behind).X < 850).Distinct().Count() == 2
    && looking.All(t => t.Target == 1 && t.Legs.First(l => l.Behind).X is > 425 and < 440 or > 1260 and < 1275));
Check("it also gets on top and looks over", Plans(200, 1128, On(Win(1, 500, 850, 700, 270)), watch: 1).Any(t => Does(t.Legs, Pose.Jump) && t.Legs[^2] is { Pose: Pose.Over, Behind: true }));
Check("on top of it already, Remy looks over from there", Plans(700, 500, On(Win(1, 500, 600, 700, 500)), watch: 1) is { Count: 300 } over && over.All(t => t.Legs is [{ Pose: Pose.Over, X: 700 }, _]));
Check("a maximised window is watched from the side of the screen", Plans(700, 1128, On(Win(1, 0, 0, 1920, 1128)), watch: 1) is { Count: 300 } corner && corner.All(t => Does(t.Legs, Pose.Peek) && t.Legs[^2].X is 0 or 1920));
Check("a window out of reach makes nobody curious", Plans(200, 1128, On(Win(1, 500, 300, 700, 300)), watch: 1).Count == 0 && Plans(200, 1128, work, watch: 9).Count == 0);
Check("an edge covered by another window is not held", Plans(200, 1128, On(Win(2, 1100, 650, 400, 478), Win(1, 500, 700, 700, 420)), watch: 1).All(t => t.Legs.First(l => l.Behind).X < 600 || !Does(t.Legs, Pose.Lean)));
var looker = Standing(200, 1128, work);
looker.Go(looking[0].Legs, 1);
while (!looker.Behind) looker.Step(1 / 60.0);
Check("while looking, Remy knows what covers it", looker.Cover == new Rectangle(500, 700, 700, 420));
looker.See(On());
Rest(looker);
Check("and just stands there when that window closes", looker is { Cover: null, Y: 1128, Ground: 0 });
var topper = Standing(850, 1128, On(Win(1, 500, 850, 700, 270)));
topper.Go([new(Pose.Jump, 850, 850), new(Pose.Over, 850, 954, 5, true), new(Pose.Over, 850, 850, 0, true)], 1);
while (!topper.Behind) topper.Step(1 / 60.0);
for (int i = 0; i < 90; i++) topper.Step(1 / 60.0);
topper.Stop();
Check("a look over the top that is cut short ends on the top", topper.Y == 850);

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
int outings = Enumerable.Range(0, 20).Sum(seed => Live(seed, TimeSpan.FromHours(1), _ => typing, out _).Count(d => d.Pose is Pose.RunRight or Pose.Curious));
Check($"while the user works, Remy sets off somewhere every {1200.0 / outings:F1} minutes", outings is > 600 and < 1800);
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
Check("the first click tickles it whenever it stands or sits around", new[] { Pose.Idle, Pose.Sit, Pose.Wave, Pose.Curious, Pose.Focus, Pose.Speak }.All(p =>
{
    var animator = new Animator(new Step(p, 3));
    return new Behaviour(animator, new Random(1)).Click(TimeSpan.Zero, 1) is not null && animator.Pose == Pose.Giggle;
}));
var talker = new Animator();
var talkerMind = new Behaviour(talker, new Random(1));
talkerMind.Talk(Pose.Speak);
Check("a click does not interrupt an answer", talkerMind.Click(TimeSpan.Zero, 1) is not null && talker.Pose == Pose.Speak);
var thinker = new Animator();
thinker.Play(new Step(Pose.Think, 0));
Check("a pat does not interrupt thinking", new Behaviour(thinker, new Random(1)).Click(TimeSpan.Zero, 1) is not null && thinker.Pose == Pose.Think);

var player = new Animator();
var playing = new Behaviour(player, new Random(1));
player.Play(new Step(Pose.Groom, 4));
Check("a pat while grooming is enjoyed, and the grooming goes on", playing.Click(TimeSpan.Zero, 1) is { } nice && !nice.Contains("gain") && player.Pose == Pose.Groom);
player.Play(new Step(Pose.Idle));
player.Play(new Step(Pose.Pebbles, 6));
Check("a click while playing makes it drop the pebble", playing.Click(TimeSpan.Zero, 1) is { } lost && !lost.Contains("gain") && player.Pose == Pose.Confused);
Finish(player);
Check("grooming takes 8 seconds and pebbles nearly 10", new[] { (Pose.Groom, 8.1), (Pose.Pebbles, 9.6) }.All(p =>
    Math.Abs(Behaviour.Activities.First(a => a.Pose == p.Item1).Steps[0].Loops * Clip.All[p.Item1].FrameMs.Sum() / 1000.0 - p.Item2) < 0.2));
var spells = Enumerable.Range(0, 20).Select(_ =>
{
    player.Play(playing.Sitting());
    var frames = new List<int>();
    int ms = 0;
    while (player.Pose == Pose.Sit) { frames.Add(player.Frame); ms += player.FrameMs; player.Advance(); }
    return (Frames: string.Join("", frames), Seconds: ms / 1000);
}).ToList();
Check($"sitting lasts {spells.Min(p => p.Seconds)}-{spells.Max(p => p.Seconds)} s, and no two spells are the same", spells.All(p => p.Seconds is > 25 and < 65) && spells.Select(p => p.Frames).Distinct().Count() == 20);
Check("the legs swing now and then, not all the time", spells.Average(p => p.Frames.Count(f => f == '0')) is > 0.5 and < 4);
player.Play(new Step(Pose.Speak, 3, "Woken"));
playing.FindItselfHigh();
Check("waking up high is a surprise", player.Bubble is not (null or "Woken") && Clip.All.Keys.Any(_ => { player.Advance(); return player.Pose == Pose.Touch && player.Frame >= 4; }));

Check("the shortcut wakes a sleeping Remy at once", Called(new Step(Pose.Sleep, 0)) is (null, Pose.Wake));
Check("the shortcut leaves a waking Remy alone", Called(new Step(Pose.Wake)) is (null, Pose.Wake));
Check("an awake Remy answers without stopping", Called(new Step(Pose.Think, 0)) is (not null, Pose.Think));
var answers = Enumerable.Range(1, 40).Select(seed =>
{
    var animator = new Animator();
    var line = new Behaviour(animator, new Random(seed)).Wake();
    // Past the short step that straightens it up.
    if (animator.Pose == Pose.Idle) animator.Advance();
    return (Line: line, animator.Pose);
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

// Conversation poses
bool held = true, ended = true;
foreach (var start in poses)
    foreach (var talk in new[] { Pose.Think, Pose.Speak, Pose.Confused })
    {
        var animator = new Animator(new Step(start, start is Pose.Sleep or Pose.Hold ? 0 : 1));
        var behaviour = new Behaviour(animator, new Random(1));
        // As the window does it: again after every frame.
        for (int i = 0; i < 60; i++) { behaviour.Talk(talk); animator.Advance(); }
        held &= animator.Pose == talk;
        behaviour.Talk(null);
        ended &= animator.IsResting || animator.Pose == Pose.Idle;
        Finish(animator);
        ended &= animator.IsResting;
    }
Check("Remy can think, speak and be confused, whatever it was doing", held);
Check("and goes back to its own life afterwards", ended);
var hasty = new Animator(new Step(Pose.Groom));
var hastyMind = new Behaviour(hasty, new Random(1));
hastyMind.Talk(Pose.Think);
hastyMind.Talk(null);
Finish(hasty);
Check("a reply stopped at once leaves no thinking behind", hasty.IsResting);

// Settings, shortcuts and startup
Check("good shortcuts are accepted, however they are written",
    new[] { "Ctrl+Alt+R", "alt + ctrl + r", "Ctrl+Shift+5", "Ctrl+Alt+Space", "Shift+Alt+F11" }.All(s => Shortcut.Problem(s) is null));
Check("F12 is refused, with or without other keys", new[] { "F12", "Ctrl+Alt+F12", "ctrl+shift+f12" }.All(s => Shortcut.Problem(s)!.Contains("F12")));
Check("Windows-key shortcuts are refused", new[] { "Win+R", "Windows+Ctrl+Alt+R" }.All(s => Shortcut.Problem(s)!.Contains("Windows key")));
Check("shortcuts other apps rely on are refused", new[] { "Ctrl+C", "Alt+F4", "F5" }.All(s => Shortcut.Problem(s)!.Contains("at least two")));
Check("nonsense is refused", new[] { "", " ", "R", "hello", "Ctrl+Alt", "Ctrl+Alt+", "Ctrl+Alt+5000", "+", "Ctrl+Alt+R+T" }.All(s => Shortcut.Problem(s) is not null));
// Two lists with the same folders are not equal by themselves.
bool Same(Settings a, Settings b) => System.Text.Json.JsonSerializer.Serialize(a) == System.Text.Json.JsonSerializer.Serialize(b);
Check("by default Remy may change files nowhere", new Settings().Folders.Length == 0);
Check("the default settings are valid", new Settings().Problem() is null && new Settings().WakeShortcut == "Ctrl+Alt+R");
Check("one shortcut cannot do two things", new Settings { HideShortcut = "alt+ctrl+r" }.Problem() is not null);

string home = Directory.CreateTempSubdirectory("remy").FullName, saved = Path.Combine(home, "Remy", "settings.json");
try
{
    string[] Backups() => Directory.GetFiles(home, "*damaged*", SearchOption.AllDirectories);
    Check("without a file, the defaults are used", Same(Settings.Load(saved, out var quiet), new Settings()) && quiet is null);
    var chosen = new Settings { WakeShortcut = "Ctrl+Shift+F9", HideShortcut = "Ctrl+Alt+H" };
    chosen.Save(saved);
    chosen.Save(saved);
    Check("settings survive a restart", Same(Settings.Load(saved, out quiet), chosen) && quiet is null && Backups().Length == 0);
    Check("the file is readable", File.ReadAllText(saved).Contains("\"Ctrl+Shift+F9\""));
    File.WriteAllText(saved, "{ \"HideShortcut\": \"Ctrl+Alt+C\" }");
    Check("an older choice that matches a new default is kept, and reported", Settings.Load(saved, out quiet) is { HideShortcut: "Ctrl+Alt+C" } older
        && quiet is null && Backups().Length == 0 && older.Problem()!.Contains("twice"));
    File.WriteAllText(saved, "{}");
    Check("a missing setting gets its default", Same(Settings.Load(saved, out quiet), new Settings()) && quiet is null);
    foreach (var broken in new[] { "", "{ \"WakeShortcut\": \"Ctrl", "null", "{ \"WakeShortcut\": null }", "{ \"WakeShortcut\": \"F12\" }", "{ \"Folders\": [null] }", "{ \"Folders\": \"C:\" }" })
    {
        File.WriteAllText(saved, broken);
        var read = Settings.Load(saved, out var notice);
        Check($"a damaged file is backed up and replaced: {broken}", Same(read, new Settings()) && notice is not null
            && Backups() is [var backup] && File.ReadAllText(backup) == broken && Same(Settings.Load(saved, out quiet), read) && quiet is null);
        foreach (var old in Backups()) File.Delete(old);
    }
    chosen.Save(saved);
    using (File.Open(saved, FileMode.Open, FileAccess.Read, FileShare.None))
        Check("a file in use is not treated as damaged", Same(Settings.Load(saved, out var notice), new Settings()) && notice is not null);
    Check("and keeps its contents", Same(Settings.Load(saved, out _), chosen) && Backups().Length == 0);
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

// The assistant, with a pretend Ollama
await Assistant();
async Task Assistant()
{
    string place = Directory.CreateTempSubdirectory("remy").FullName;
    try
    {
        var memory = new Memory(Path.Combine(place, "Remy", "memory.json"));
        using var server = new FakeOllama();
        using var ollama = new Ollama(server.Address, TimeSpan.FromSeconds(1.5), TimeSpan.FromSeconds(1.5));
        var tools = new Tools(new FakeComputer(place), () => [], new ActionLog(Path.Combine(place, "actions.log")));
        var talk = new Conversation(ollama, memory, tools, (_, _) => Task.FromResult(false));
        // What the user would see: the words, and the problem if there was one.
        async Task<(string Words, string? Problem)> Ask(string question, Conversation? with = null, CancellationToken cancel = default, Action? onWords = null)
        {
            string words = "";
            try { await (with ?? talk).Ask(question, w => { words += w; onWords?.Invoke(); }, cancel); }
            catch (AssistantException e) { return (words, e.Message); }
            return (words, null);
        }

        server.Answer = async (_, send) => { await send(FakeOllama.Words("Hi ")); await send(FakeOllama.Words("there!")); await send(FakeOllama.End); };
        int pieces = 0;
        Check("a reply arrives piece by piece", await Ask("hello", onWords: () => pieces++) == ("Hi there!", null) && pieces == 2);
        Check("the request names the model, a 4096 context, no thinking, and unloading when idle", server.Asked is var sent && sent.GetProperty("model").GetString() == "qwen3.5:2b"
            && sent.GetProperty("options").GetProperty("num_ctx").GetInt32() == 4096 && !sent.GetProperty("think").GetBoolean() && sent.GetProperty("keep_alive").GetString() == "5m");
        string[] Roles() => [.. server.Asked.GetProperty("messages").EnumerateArray().Select(m => m.GetProperty("role").GetString()!)];
        await Ask("and again");
        Check("the next question brings the earlier ones along", Roles() is ["system", "user", "assistant", "user"]);
        for (int i = 0; i < 6; i++) await Ask(new string('x', 1900));
        Check("only the latest part of a long conversation goes along", Roles() is { Length: 8 } roles && roles[1] == "user");
        await ollama.Load(default);
        Check("loading the model asks nothing", Roles().Length == 0);

        // Each failure must say something of its own, and the next question must work again.
        async Task Fails(string what, string says, string heard, Func<Stream, Func<string, Task>, Task> answer, int status = 200)
        {
            var good = server.Answer;
            (server.Answer, server.Status) = (answer, status);
            var (words, problem) = await Ask("hello");
            Check($"{what}: {problem}", words == heard && problem?.Contains(says) == true);
            (server.Answer, server.Status) = (good, 200);
            Check("  and the next question works", await Ask("hello") == ("Hi there!", null));
        }
        await Fails("no reply in time", "too long", "", (_, _) => Task.Delay(2500));
        await Fails("a reply that stalls", "too long", "Once", async (_, send) => { await send(FakeOllama.Words("Once")); await Task.Delay(2500); });
        await Fails("a dropped connection", "lost the connection", "Once", async (_, send) => { await send(FakeOllama.Words("Once")); await Task.Delay(100); });
        await Fails("a missing model", "ollama pull qwen3.5:2b", "", (_, send) => send("""{"error":"model 'qwen3.5:2b' not found"}"""), 404);
        await Fails("too little memory", "more system memory", "", (_, send) => send("""{"error":"model requires more system memory (2.4 GiB) than is available (1.0 GiB)"}"""), 500);
        await Fails("an error halfway", "runner stopped", "Once", async (_, send) => { await send(FakeOllama.Words("Once")); await send("""{"error":"runner stopped"}"""); });
        await Fails("nonsense", "could not read", "", (_, send) => send("<html>"));
        await Fails("an empty reply", "another way", "", (_, send) => send(FakeOllama.End));
        await Fails("a slow but steady reply does not time out, until it is cut off", "lost the connection", "aaaa", async (_, send) =>
        {
            for (int i = 0; i < 4; i++) { await Task.Delay(700); await send(FakeOllama.Words("a")); }
            await Task.Delay(100);
        });

        using (var stop = new CancellationTokenSource())
        {
            var good = server.Answer;
            bool gone = false;
            server.Answer = async (stream, send) =>
            {
                await send(FakeOllama.Words("Once"));
                // Reads nothing until Remy hangs up.
                try { gone = await stream.ReadAsync(new byte[1]) == 0; } catch (IOException) { gone = true; }
            };
            var clock = System.Diagnostics.Stopwatch.StartNew();
            bool cancelled = false;
            try { await Ask("hello", cancel: stop.Token, onWords: () => stop.CancelAfter(50)); } catch (OperationCanceledException) { cancelled = true; }
            Check($"cancelling stops at once ({clock.ElapsedMilliseconds} ms)", cancelled && clock.ElapsedMilliseconds < 1000);
            await Task.Delay(200);
            Check("and hangs up, so Ollama stops working too", gone);
            server.Answer = good;
            await Ask("hello");
            Check("half a reply stays part of the conversation", server.Asked.GetProperty("messages").EnumerateArray().Any(m => m.GetProperty("content").GetString() == "Once"));
        }

        using (var nobody = new Ollama("http://127.0.0.1:1"))
            Check("without Ollama, Remy says so", await Ask("hello", new Conversation(nobody, memory, tools, (_, _) => Task.FromResult(false))) is ("", { } none) && none.Contains("not running"));

        // Memory
        Check("only a request to remember is one", Memory.Request("Remember that I like\n tea.") == "I like tea." && Memory.Request("please remember: my cat is Momo") == "my cat is Momo"
            && new[] { "Remember that film?", "do you remember me", "remember", "remember that", "remember when we met", "remembering is hard" }.All(t => Memory.Request(t) is null));
        Check("memory starts empty", memory.Read().Length == 0);
        Check("Remy repeats what it will remember", await Ask("Remember that I like tea") is (var kept, null) && kept.Contains("I like tea") && memory.Read() is ["I like tea"]);
        await Ask("hello");
        string Introduced() => server.Asked.GetProperty("messages")[0].GetProperty("content").GetString()!;
        Check("the model gets the facts", Introduced().Contains("- I like tea"));
        memory.Save(["I like coffee ", "", " Momo is my cat"]);
        Check("facts can be edited, and survive a restart", new Memory(Path.Combine(place, "Remy", "memory.json")).Read() is ["I like coffee", "Momo is my cat"]);
        string file = Path.Combine(place, "Remy", "memory.json");
        using (File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None))
            Check("a file in use is reported, not overwritten", await Ask("remember that I am here") is ("", { } busy) && busy.Contains("could not read my memory"));
        Check("and keeps its facts", memory.Read().Length == 2);
        Check("a full memory says so", await Ask("remember that " + new string('x', 1990)) is ("", { } full) && full.Contains("full") && memory.Read().Length == 2);
        memory.Save([]);
        await Ask("hello");
        Check("cleared facts are gone", memory.Read().Length == 0 && !Introduced().Contains("coffee"));
        File.WriteAllText(file, "[\"half");
        Check("a damaged memory is backed up, and said", await Ask("hello") is ("", { } hurt) && hurt.Contains("damaged") && Directory.GetFiles(Path.Combine(place, "Remy"), "*damaged*").Length == 1);
        Check("and the next question works", await Ask("hello") == ("Hi there!", null));
    }
    finally { Directory.Delete(place, true); }
}

// Tools and permissions
await ToolTests.Run(Check);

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
            Check($"live: called back, Remy drops in from the top ({top} to {entrance[^1].Top}), lands and waves", top < floor - 200 && entrance[^1].Top > top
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
            // A real mouse, because Windows decides whether a click arrives at all.
            var old = System.Windows.Forms.Cursor.Position;
            var from = pet.Pet;
            var hand = new Point(from.X + from.Width / 2, from.Y + from.Height * 6 / 10);
            System.Windows.Forms.Cursor.Position = hand;
            await Task.Delay(200);
            Native.Mouse(0x2);
            await Task.Delay(100);
            for (int i = 1; i <= 10; i++) { System.Windows.Forms.Cursor.Position = new Point(hand.X - i * 12, hand.Y - i * 30); await Task.Delay(16); }
            await Task.Delay(300);
            Check($"live: the mouse picks Remy up ({pet.Showing})", pet.Showing is Pose.Hold or Pose.Scruff && pet.Pet.Y < from.Y - 60 && pet.Pet.X < from.X - 60);
            Native.Mouse(0x4);
            await Task.Delay(2500);
            Check("live: let go, it falls back down", pet.Showing is not (Pose.Hold or Pose.Scruff) && Math.Abs(pet.Body.Y - from.Bottom) < 60);
            var at = pet.Pet;
            System.Windows.Forms.Cursor.Position = new Point(at.X + at.Width / 2, at.Y + at.Height * 6 / 10);
            await Task.Delay(300);
            Native.Mouse(0x2);
            Native.Mouse(0x4);
            Check("live: a click makes it giggle", (await Watch(800)).Any(s => s.Pose == Pose.Giggle));
            System.Windows.Forms.Cursor.Position = old;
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

// Nothing staged: Remy among the windows that happen to be open, choosing for itself.
if (args is ["--live-alone"])
{
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            var p = new PetWindow();
            int outings = 0;
            // On a PC nobody touches, a nap takes most of the four minutes. It starts asleep, which does not count.
            bool awake = false, napped = false;
            Pose? last = null;
            p.Log = line => Console.WriteLine($"     {DateTime.Now:HH:mm:ss} {line}");
            p.Show();
            for (long end = Environment.TickCount64 + 240_000; Environment.TickCount64 < end; await Task.Delay(50))
            {
                if (p.Body.Pose is not null && last is null) outings++;
                last = p.Body.Pose;
                awake |= p.Showing == Pose.Idle;
                napped |= awake && p.Showing == Pose.Sleep;
            }
            Check($"live: by itself, Remy set off {outings} times in 4 minutes{(napped ? ", and took a nap" : "")}", outings >= 2 || napped);
            p.Close();
            app.Shutdown();
        };
        app.Run();
    });
    ui.SetApartmentState(ApartmentState.STA);
    ui.Start();
    ui.Join();
}

// The moves for a working window, the taskbar, the pebble and waking up high.
if (args is ["--live-moods", ..])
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
                void Snap(string name)
                {
                    if (args.Length < 2) return;
                    using var shot = new Bitmap(p.Bounds.Width + 100, p.Bounds.Height + 160);
                    using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(p.Bounds.X - 50, p.Bounds.Y - 80, 0, 0, shot.Size);
                    shot.Save(Path.Combine(args[1], name + ".png"));
                }
                while (child.MainWindowHandle == 0) { await Task.Delay(100); child.Refresh(); }
                var win = child.MainWindowHandle;
                var screen = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
                Native.SetWindowPos(win, 0, screen.Left + 600, screen.Bottom - 420, 700, 410, 0x14);
                p.Show();
                await Task.Delay(300);

                // Carried up while asleep, then woken by the shortcut.
                p.PickUp(Pose.Hold);
                mouse = new(screen.Left + 900, screen.Bottom - 560);
                await Task.Delay(300);
                p.LetGo();
                await Until(() => !p.Body.IsMoving, 3000);
                bool up = p.Showing == Pose.Sleep && p.Body.Ground == win;
                mouse = new(-9999, -9999);
                p.Wake();
                bool shocked = await Until(() => p.Showing == Pose.Touch, 6000) && p.ShowingFrame >= 4;
                await Task.Delay(200);
                Snap("High");
                Check("live: carried up asleep, Remy wakes up startled", up && shocked);
                await Until(() => p.Showing == Pose.Idle, 6000);
                await Task.Delay(400);

                Desk Now() => new(WindowTracker.Read().Where(w => w.Id == win).ToList(), [screen], p.Pet.Size);
                async Task Look(string name, Func<Leg[], bool> want)
                {
                    var trip = Enumerable.Range(0, 400).Select(i => Roam.Plan(p.Body, Now(), p.Pet.Size, new Random(i), [], watch: win)).FirstOrDefault(t => t is { } found && want(found.Legs));
                    if (trip is not { } go) { Check($"live: a way to {name}", false); return; }
                    p.Act(new Step(Pose.Idle));
                    p.Start(go.Legs, go.Target);
                    var deep = go.Legs.First(l => l.Behind);
                    bool there = await Until(() => p.Body.Behind && (p.Body.X, p.Body.Y) == (deep.X, deep.Y), 12000);
                    await Task.Delay(1000);
                    Snap(name);
                    bool back = await Until(() => !p.Body.IsMoving, 9000);
                    Check($"live: {name}", there && back && !p.Body.Behind);
                    await Task.Delay(200);
                }
                await Look("looks over the top", l => l[^1].Pose == Pose.Over);
                p.Settle(screen.Left + 300, screen.Bottom);
                await Until(() => !p.Body.IsMoving, 3000);
                await Look("looks around the left side", l => l.FirstOrDefault(x => x.Pose == Pose.Lean) is { } c && c.X < screen.Left + 700);
                await Look("looks around the right side", l => l.FirstOrDefault(x => x.Pose == Pose.Lean) is { } c && c.X > screen.Left + 1200);

                double floor = p.Pet.Bottom;
                p.Act(new Step(Pose.Idle), new Step(Pose.Sit, From: 5), new Step(Pose.Sit));
                await Until(() => p.Showing == Pose.Sit, 5000);
                await Task.Delay(300);
                Snap("Sit");
                Check($"live: sitting on the taskbar, the legs hang {p.Pet.Bottom - floor} px lower", p.Showing == Pose.Sit && p.Pet.Bottom - floor > 20);

                p.Act(new Step(Pose.Idle));
                p.Act(new Step(Pose.Pebbles, 6));
                await Task.Delay(700);
                p.Click(1);
                await Task.Delay(300);
                Snap("Pebble1");
                await Task.Delay(700);
                Snap("Pebble2");
                Check("live: a click makes it drop the pebble", p.Showing == Pose.Confused);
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
                DateTime until = DateTime.Now.AddSeconds(30), sat = DateTime.Now;
                while (DateTime.Now < until)
                {
                    // Long enough to see it sit, not the whole rest.
                    if (p.Showing != Pose.Sit) sat = DateTime.Now;
                    if (!p.Body.IsMoving && (p.Showing != Pose.Sit || DateTime.Now - sat > TimeSpan.FromSeconds(1.5))) p.SetOff();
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
                var toIcon = Enumerable.Range(0, 200).Select(i => Roam.Plan(p.Body, bare, p.Pet.Size, new Random(i), found)).FirstOrDefault(t => t?.Legs[^1].Pose == Pose.Tap);
                Check($"live: {found.Count} taskbar icons found, with a way to one", toIcon is not null);
                if (toIcon is { } visit)
                {
                    for (int i = 0; i < 160 && p.Showing != Pose.Idle; i++) await Task.Delay(50);
                    p.Start(visit.Legs, visit.Target);
                    for (int i = 0; i < 300 && p.Showing != Pose.Tap; i++) await Task.Delay(50);
                    Check("live: Remy touches it", p.Showing == Pose.Tap);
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

// The chat on the real desktop. "--live-chat" uses a pretend Ollama; "--live-ollama" the real one, and waits for it to be stopped.
// "--live-tools" needs no Ollama, but opens real apps.
if (args is ["--live-chat" or "--live-ollama" or "--live-tools", ..])
{
    bool isReal = args[0] == "--live-ollama", isTools = args[0] == "--live-tools";
    var ui = new Thread(() =>
    {
        var app = new System.Windows.Application { ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown };
        System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        app.Startup += async (_, _) =>
        {
            string place = Directory.CreateTempSubdirectory("remy").FullName;
            using var server = new FakeOllama();
            using var ollama = isReal ? new Ollama() : new Ollama(server.Address);
            var pet = new PetWindow();
            string chosen = Directory.CreateDirectory(Path.Combine(place, "Chosen")).FullName;
            var pretend = new FakeComputer(chosen);
            var tools = new Tools(isTools ? new Computer() : pretend, () => [chosen], new ActionLog(Path.Combine(place, "actions.log")));
            var chat = new ChatWindow(pet, ollama, new Memory(Path.Combine(place, "memory.json")), tools);
            IEnumerable<System.Windows.DependencyObject> Parts(System.Windows.DependencyObject part) =>
                System.Windows.LogicalTreeHelper.GetChildren(part).OfType<System.Windows.DependencyObject>().SelectMany(p => Parts(p).Prepend(p));
            System.Windows.Controls.TextBox Text(string name) => Parts(chat).OfType<System.Windows.Controls.TextBox>().Single(t => System.Windows.Automation.AutomationProperties.GetName(t) == name);
            void Press(string label) => Parts(chat).OfType<System.Windows.Controls.Button>().Single(b => (string)b.Content == label)
                .RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            string Status() => Parts(chat).OfType<System.Windows.Controls.TextBlock>().Single(t => System.Windows.Automation.AutomationProperties.GetLiveSetting(t) != System.Windows.Automation.AutomationLiveSetting.Off).Text;
            BubbleWindow Bubble() => app.Windows.OfType<BubbleWindow>().Single();
            string? Said() => Bubble() is { IsVisible: true } b ? Parts(b).OfType<System.Windows.Controls.TextBlock>().Single().Text : null;
            void Ask(string question) { Text("Ask Remy something").Text = question; Press("Send"); }
            async Task<bool> Until(Func<bool> done, int seconds = 10)
            {
                for (long end = Environment.TickCount64 + seconds * 1000; Environment.TickCount64 < end; await Task.Delay(20)) if (done()) return true;
                return done();
            }
            void Picture(string name)
            {
                if (args.Length < 2) return;
                // Only these windows, not the user's screen.
                var all = Rectangle.Union(chat.IsVisible ? Native.Bounds(new System.Windows.Interop.WindowInteropHelper(chat).Handle) : pet.Bounds, Rectangle.Union(pet.Bounds, Bubble().IsVisible ? Bubble().Bounds : pet.Bounds));
                using var shot = new Bitmap(all.Width, all.Height);
                using (var g = Graphics.FromImage(shot))
                {
                    g.Clear(Color.DarkSeaGreen);
                    foreach (var w in new System.Windows.Window[] { chat, pet, Bubble() }.Where(w => w.IsVisible))
                    {
                        var image = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(w.ActualWidth * 1.5), (int)Math.Ceiling(w.ActualHeight * 1.5), 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
                        image.Render(w);
                        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                        using var bytes = new MemoryStream();
                        png.Save(bytes);
                        using var picture = Image.FromStream(bytes);
                        var at = Native.Bounds(new System.Windows.Interop.WindowInteropHelper(w).Handle);
                        g.DrawImage(picture, at.X - all.X, at.Y - all.Y, at.Width, at.Height);
                    }
                }
                shot.Save(Path.Combine(args[1], name + ".png"));
            }
            // What Remy's movement clock would feel: one call per screen refresh. Hops keep it really moving.
            async Task<(double Rate, double Worst, int Hops)> Smoothness(Func<bool> until, int seconds)
            {
                bool running = true;
                int ticks = 0, hops = 0;
                double worst = 0;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var thread = new Thread(() =>
                {
                    double last = clock.Elapsed.TotalMilliseconds;
                    while (Volatile.Read(ref running))
                    {
                        Native.DwmFlush();
                        app.Dispatcher.Invoke(() => { double now = clock.Elapsed.TotalMilliseconds; worst = Math.Max(worst, now - last); last = now; ticks++; }, System.Windows.Threading.DispatcherPriority.Send);
                    }
                }) { IsBackground = true };
                thread.Start();
                await Until(() =>
                {
                    if (clock.ElapsedMilliseconds > (hops + 1) * 1500 && !pet.Body.IsMoving) { hops++; pet.Start([new(Pose.Jump, pet.Body.X, pet.Body.Y)], pet.Body.Ground); }
                    return until();
                }, seconds);
                Volatile.Write(ref running, false);
                return (ticks / clock.Elapsed.TotalSeconds, worst, hops);
            }

            pet.Show();
            // The answer to opening the chat, which only loads the model.
            server.Answer = (_, send) => send(FakeOllama.End);
            // Another app has the keyboard, and a real key press opens the chat; Windows gives the focus to nothing less.
            using var keys = new Hotkeys(() => { }, chat.Open);
            keys.Set("", "Ctrl+Alt+Shift+F23");
            using var other = System.Diagnostics.Process.Start(Environment.ProcessPath!, "--window");
            await Until(() => { other.Refresh(); return other.MainWindowHandle != 0; });
            async Task<bool> OpensByKey()
            {
                Native.Press(0x11, 0x12, 0x10, 0x86);
                return await Until(() => Native.GetForegroundWindow() == new System.Windows.Interop.WindowInteropHelper(chat).Handle, 3);
            }
            bool byKey = await OpensByKey();
            Native.SetForegroundWindow(other.MainWindowHandle);
            await Until(() => Native.GetForegroundWindow() == other.MainWindowHandle, 3);
            chat.Close();
            bool again = await OpensByKey();
            chat.Close();
            // Windows picks which app; it must be one the user can see.
            bool back = await Until(() => Native.GetForegroundWindow() is var next && Native.IsWindowVisible(next) && !app.Windows.OfType<System.Windows.Window>().Any(w => new System.Windows.Interop.WindowInteropHelper(w).Handle == next), 1);
            Check("live: its shortcut opens the chat, and closing gives the keyboard to another app", byKey && again && back);
            await OpensByKey();
            other.Kill();
            Check($"live: the chat opens beside Remy, with the cursor in it", chat.IsActive && Text("Ask Remy something").IsKeyboardFocused
                && !Native.Bounds(new System.Windows.Interop.WindowInteropHelper(chat).Handle).IntersectsWith(pet.Pet));
            Check($"live: it gets ready ({Status()})", await Until(() => Status() == "Ready", 60));
            Picture("Ready");

            // Asks to delete a file and waits for the question.
            string notes = Path.Combine(chosen, "notes.txt");
            System.Windows.Controls.Button Answer(string label) => Parts(chat).OfType<System.Windows.Controls.Button>().Single(b => (string)b.Content == label);
            async Task<bool> AsksToDelete()
            {
                File.WriteAllText(notes, "keep me");
                Ask("Delete notes.txt");
                return await Until(() => Answer("No").IsVisible && pet.Showing == Pose.Ask, 5);
            }
            bool IsKept() => File.Exists(notes) && File.ReadAllText(notes) == "keep me";

            if (isTools)
            {
                string? app = Array.IndexOf(args, "--app") is >= 0 and var at ? args[at + 1] : null;
                Ask(app is null ? "Open Chrome" : $"Open {app} and Chrome");
                await Until(() => Status() == "Ready" || Status().StartsWith("I "), 25);
                string opened = Text("Conversation").Text;
                Console.WriteLine("     " + opened.ReplaceLineEndings(" / "));
                Check("live: real apps open", opened.Contains("I opened Google Chrome") && (app is null || opened.Contains($"I opened {app}")));
                await Task.Delay(1500);
                // Remy needs the keyboard to pass it on, as it has after a question typed in the chat.
                await OpensByKey();
                Ask("Switch to chrome");
                await Until(() => Status() != "Thinking...", 10);
                Console.WriteLine("     " + Text("Conversation").Text.Split("You:")[^1].ReplaceLineEndings(" / "));
                bool isFront = await Until(() => WindowTracker.Titles().Any(w => w.Id == Native.GetForegroundWindow() && w.App == "chrome"), 2);
                Check("live: switching brings a real window to the front, or asks which one", isFront || tools.IsWaiting);
                await OpensByKey();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Ask("Find ARCHITECTURE.md on E:");
                await Until(() => Status() == "Ready", 25);
                Check($"live: a file on E: is found ({clock.Elapsed.TotalSeconds:F1} s)", Text("Conversation").Text.Split("You:")[^1].Contains(@"\ARCHITECTURE.md"));
                Picture("Found");
                Check("live: deleting asks first", await AsksToDelete());
                Press("No");
                Check("live: declined, nothing changed", await Until(() => Status() == "Ready", 5) && IsKept());
            }
            else if (isReal)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Ask("What do otters like to eat?");
                await Until(() => pet.Showing == Pose.Speak && Status() == "Answering...", 60);
                Console.WriteLine($"     first words after {clock.Elapsed.TotalSeconds:F1} s");
                Check("live: a real answer arrives", await Until(() => Status() == "Ready", 60));
                Console.WriteLine("     " + Text("Conversation").Text.ReplaceLineEndings(" / "));
                Picture("Answer");
                Ask("Tell me a long story about an otter who crosses the sea. Make it at least 400 words.");
                await Until(() => Status() == "Answering...", 60);
                var (rate, worst, hops) = await Smoothness(() => Status() != "Answering...", 12);
                Check($"live: Remy moves smoothly during a real answer ({rate:F0} updates per second, longest gap {worst:F0} ms, {hops} hops)", rate >= 55 && worst < 100);
                Press("Stop");
                Check($"live: stopping works ({Status()})", await Until(() => Status() == "Stopped.", 3));
                Ask("Tell me a long story about an otter who climbs a mountain. Make it at least 600 words.");
                await Until(() => Status() == "Answering...", 60);
                Console.WriteLine("STOP OLLAMA NOW");
                Console.Out.Flush();
                await Until(() => Status() != "Answering...", 60);
                Check($"live: a stopped Ollama is explained ({Status()})", Status().Contains("Ollama") && await Until(() => pet.Showing == Pose.Confused, 3));
                await Task.Delay(300);
                Picture("Stopped");
                Ask("Are you there?");
                Check("live: and so is asking without it", await Until(() => Status().Contains("not running"), 15));
                Console.WriteLine($"     ({Status()})");
                Check("live: Remy carries on afterwards", await Until(() => Said() is null, 20) && pet.Showing != Pose.Confused);
            }
            else
            {
                var go = new TaskCompletionSource();
                server.Answer = async (_, send) => { await go.Task; await send(FakeOllama.Words("Fish! ")); await Task.Delay(400); await send(FakeOllama.Words("And more fish.")); await send(FakeOllama.End); };
                Ask("What do otters eat?");
                Check($"live: asked while asleep, Remy wakes up and thinks", await Until(() => pet.Showing == Pose.Think, 12) && Said() == "Hmm...");
                Picture("Thinking");
                var frames = new HashSet<int>();
                await Until(() => { frames.Add(pet.ShowingFrame); return false; }, 2);
                Check("live: the thinking keeps moving", frames.Count >= 5 && pet.Showing == Pose.Think);
                go.SetResult();
                Check("live: it speaks the answer", await Until(() => pet.Showing == Pose.Speak && Said() == "Fish! And more fish.", 3));
                Picture("Speaking");
                Check("live: a short answer leaves the box small", !Text("Conversation").IsVisible);
                Check("live: and falls quiet after a while", await Until(() => pet.Showing != Pose.Speak && Said() is null, 6));

                server.Answer = async (_, send) => { for (int i = 0; i < 160; i++) { await send(FakeOllama.Words("splash ")); await Task.Delay(50); } await send(FakeOllama.End); };
                Ask("Tell me a story");
                await Until(() => Status() == "Answering...");
                var mouth = new HashSet<int>();
                var (rate, worst, hops) = await Smoothness(() => { if (pet.Showing == Pose.Speak) mouth.Add(pet.ShowingFrame); return Status() == "Ready"; }, 15);
                Check($"live: Remy moves smoothly during a long answer ({rate:F0} updates per second, longest gap {worst:F0} ms, {hops} hops)", rate >= 55 && worst < 100);
                Check("live: and its mouth keeps moving", mouth.Count >= 5);
                var bounds = Native.Bounds(new System.Windows.Interop.WindowInteropHelper(chat).Handle);
                Check("live: a long answer opens the conversation, on the screen", Text("Conversation").IsVisible && Said()?.Contains("in the chat") == true
                    && System.Windows.Forms.Screen.FromRectangle(bounds).WorkingArea is var room && bounds.Top >= room.Top && bounds.Bottom <= room.Bottom);
                Picture("Long");

                Ask("Another one");
                await Until(() => Status() == "Answering...");
                chat.CancelReply();
                Check("live: the cancel shortcut stops it", await Until(() => Status() == "Stopped." && Said() is null && pet.Showing != Pose.Speak, 2));
                server.Answer = async (_, send) => { await send(FakeOllama.Words("Once")); await Task.Delay(100); };
                Ask("And now?");
                Check($"live: a failure confuses Remy, and is explained", await Until(() => pet.Showing == Pose.Confused, 3) && Said()?.Contains("lost the connection") == true && Status() == Said());
                await Task.Delay(300);
                Picture("Failed");
                Ask("Remember that I like tea");
                Check($"live: remembering works without Ollama ({Status()})", Said()?.Contains("I like tea") == true && Status() == "Ready");
                Press("Memory");
                Check("live: the memory can be seen", Text("What Remy remembers") is { IsVisible: true, Text: "I like tea" });
                await Task.Delay(200);
                Picture("Memory");
                Press("Clear all");
                Press("Save");
                Press("Memory");
                Check("live: and cleared", Text("What Remy remembers").Text == "");
                Press("Back");

                // The approval
                await OpensByKey();
                bool asks = await AsksToDelete();
                Console.WriteLine($"     asks {asks}, says {Said()}, no has the focus {Answer("No").IsKeyboardFocused}, yes can be used {Answer("Yes, delete").IsEnabled}, chat is in front {chat.IsActive}");
                Check("live: before a deletion Remy asks, with the exact file, and the buttons start at No", asks && Said()?.Contains("Shall I") == true && Answer("No").IsKeyboardFocused
                    && !Answer("Yes, delete").IsEnabled && Parts(chat).OfType<System.Windows.Controls.TextBlock>().Any(t => t.IsVisible && t.Text.StartsWith(notes)));
                Check("live: too soon, the yes button cannot be used", !Answer("Yes, delete").Focus() && IsKept());
                await Until(() => Answer("Yes, delete").IsEnabled, 2);
                await Task.Delay(300);
                Picture("Approval");
                await OpensByKey();
                Native.Press(0x0D);
                Check("live: Enter means no", await Until(() => Status() == "Ready", 3) && IsKept() && Text("Conversation").Text.EndsWith("left everything as it was."));
                await OpensByKey();
                await AsksToDelete();
                Native.Press(0x1B);
                Check("live: Escape means no", await Until(() => Status() == "Stopped.", 3) && IsKept() && !Answer("No").IsVisible);
                await AsksToDelete();
                chat.Close();
                Check("live: closing the chat means no", await Until(() => Status() == "Stopped.", 3) && IsKept());
                chat.Open();
                await AsksToDelete();
                await Until(() => Answer("Yes, delete").IsEnabled, 2);
                Press("Yes, delete");
                Check("live: yes deletes it, and says so", await Until(() => Status() == "Ready", 3) && !File.Exists(notes) && pretend.Recycled is [var gone] && gone == notes && Said()?.Contains("Recycle Bin") == true);
                pretend.Delay = TimeSpan.FromSeconds(4);
                Ask("Open Word");
                var (free, longest, jumps) = await Smoothness(() => Status() == "Ready", 8);
                pretend.Delay = default;
                Check($"live: Remy keeps moving while a tool is slow ({free:F0} updates per second, longest gap {longest:F0} ms, {jumps} hops)", free >= 55 && longest < 100 && pretend.Opened.Count == 1);
                var form = new SettingsWindow(new Settings { Folders = [chosen] }, false, (_, _) => null);
                form.Show();
                await Task.Delay(300);
                Check("live: the settings show the folders", Parts(form).OfType<System.Windows.Controls.TextBox>().Any(t => t.IsVisible && t.Text == chosen && System.Windows.Automation.AutomationProperties.GetName(t).StartsWith("Folders")));
                if (args.Length > 1)
                {
                    var image = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(form.ActualWidth * 1.5), (int)(form.ActualHeight * 1.5), 144, 144, System.Windows.Media.PixelFormats.Pbgra32);
                    image.Render(form);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(image));
                    using var file = File.Create(Path.Combine(args[1], "Settings.png"));
                    png.Save(file);
                }
                form.Close();

                server.Answer = async (_, send) => { await Task.Delay(300); await send(FakeOllama.Words("Hidden hello")); await send(FakeOllama.End); };
                Press("Less");
                pet.ToggleVisible();
                pet.ToggleVisible();
                Ask("Are you hidden?");
                Check("live: a hidden Remy answers in the window", await Until(() => Text("Conversation").IsVisible && Text("Conversation").Text.EndsWith("Hidden hello"), 3) && !Bubble().IsVisible);
                pet.ToggleVisible();
                chat.Close();
                bool closed = !chat.IsVisible;
                chat.Open();
                Check("live: closed and opened again, the conversation is still there", closed && Text("Conversation").Text.Contains("Are you hidden?"));
            }
            Directory.Delete(place, true);
            app.Shutdown();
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
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, [System.Runtime.InteropServices.Out] int[] sides);
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "mouse_event")] static extern void MouseEvent(uint what, int x, int y, uint data, UIntPtr extra);
    /// <summary>2 presses the left button where the cursor is, 4 lets go.</summary>
    public static void Mouse(uint what) => MouseEvent(what, 0, 0, 0, 0);
    /// <summary>Presses these keys together, then releases them.</summary>
    public static void Press(params byte[] keys)
    {
        foreach (var key in keys) keybd_event(key, 0, 0, 0);
        foreach (var key in keys.Reverse()) keybd_event(key, 0, 2, 0);
    }
    public static Rectangle Bounds(IntPtr window)
    {
        var s = new int[4];
        GetWindowRect(window, s);
        return Rectangle.FromLTRB(s[0], s[1], s[2], s[3]);
    }
}
