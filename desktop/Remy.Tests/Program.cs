// Run with: dotnet run --project desktop/Remy.Tests
// Add "-- --live" to also check hiding on the real desktop (10 seconds).
using System.Drawing;
using System.IO;
using Remy;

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
Check("one click pats a sleeping Remy, who stays asleep", napping.Click(1) is not null && napper.Pose == Pose.Sleep);
Check("two clicks do not wake it", napping.Click(2) is null && napper.Pose == Pose.Sleep);
Check("three clicks wake it", napping.Click(3) is null && napper.Pose == Pose.Wake);
Check("clicks while waking are ignored", napping.Click(1) is null && napper.Pose == Pose.Wake);
Finish(napper);
Check("it ends up awake", napper.IsResting);
Check("a pat while awake gets a wave", napping.Click(1) is not null && napper.Pose == Pose.Wave);
var thinker = new Animator();
thinker.Play(new Step(Pose.Think, 0));
Check("a pat does not interrupt thinking", new Behaviour(thinker, new Random(1)).Click(1) is not null && thinker.Pose == Pose.Think);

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
    // A new name, because WPF caches images by path.
    Save("hang.png", 500);
    string error = "";
    try { Sprites.Load(folder); } catch (InvalidDataException e) { error = e.Message; }
    Check("wrongly sized art is reported by name and size", error.Contains("hang.png") && error.Contains("768x208"));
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
            pet.ToggleVisible();
            Check("live: hiding also hides the bubble", !pet.IsVisible && !Bubble());
            await Task.Delay(5000);
            Check("live: the bubble stays hidden", !Bubble());
            pet.ToggleVisible();
            // Without a real pause, the sleep bubble would be over by now.
            Check("live: showing carries on where it stopped", pet.IsVisible && Bubble());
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

Console.WriteLine(failed == 0 ? "All checks passed." : $"{failed} failed.");
return failed;
