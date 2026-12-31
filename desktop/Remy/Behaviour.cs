namespace Remy;

/// <summary>
/// Decides what Remy does when nobody is asking for anything. Time is passed in, so tests can
/// run a whole day at once.
/// </summary>
public sealed class Behaviour(Animator animator, Random random)
{
    /// <param name="Active">Chance weight while the user is working; 0 means never.</param>
    /// <param name="Idle">Chance weight while the computer is quiet.</param>
    /// <param name="Cooldown">Shortest time from one start to the next.</param>
    public sealed record Activity(Pose Pose, int Active, int Idle, TimeSpan Cooldown, params Step[] Steps);

    static readonly TimeSpan QuietAfter = TimeSpan.FromSeconds(90);
    // Time the CPU average needs to mostly catch up; longer than app launches and page loads.
    static readonly TimeSpan CpuMemory = TimeSpan.FromSeconds(20);
    const double BusyAbove = 0.6, CalmBelow = 0.35;
    const int FocusWeight = 12;

    public static readonly IReadOnlyList<Activity> Activities =
    [
        // About the window the user works in. The window code replaces the steps with a journey there, or elsewhere if there is no way.
        new(Pose.Curious, 4, 2, TimeSpan.FromMinutes(1), new Step(Pose.Curious, 2)),
        new(Pose.Groom, 3, 4, TimeSpan.FromMinutes(1), new Step(Pose.Groom, 4)),
        new(Pose.Pebbles, 3, 4, TimeSpan.FromSeconds(90), new Step(Pose.Pebbles, 6)),
        // Update plays Sitting instead of these steps.
        new(Pose.Sit, 4, 5, TimeSpan.FromSeconds(90), new Step(Pose.Sit)),
        new(Pose.Wave, 1, 0, TimeSpan.FromMinutes(15), new Step(Pose.Wave, 2)),
        // Going somewhere. The window code replaces the steps with a real journey.
        new(Pose.RunRight, 8, 8, TimeSpan.FromSeconds(30), new Step(Pose.RunRight, 4)),
        // A nap of about four minutes. Only a quiet computer starts one.
        new(Pose.Sleep, 0, 5, TimeSpan.FromMinutes(15), new Step(Pose.Sleep, 2, "z z z"), new Step(Pose.Sleep, 115), new Step(Pose.Wake)),
        // Weighted only while the computer is busy.
        new(Pose.Focus, 0, 0, TimeSpan.FromSeconds(30), new Step(Pose.Focus, 10)),
    ];

    static readonly string[] AsleepPats = ["mmh...", "zz... hehe...", "...warm..."];
    static readonly string[] AwakePats = ["Hehe!", "That tickles!", "Again, again!"];
    static readonly string[] GroomPats = ["Mmm... right there.", "Ahh, that's nice.", "A bit to the left..."];
    static readonly string[] Dropped = ["My pebble!", "Hey! I dropped it!", "Nooo, my favourite one!"];
    static readonly string[] Lifted = ["Eep! How did I get so HIGH?!", "Whoa! Who put me up here?", "Wait... where did the floor go?!"];
    static readonly string[] Woken = ["Mmh... I'm up, I'm up!", "Oh! Hi! I was just resting my eyes.", "Five more min... okay!"];

    static readonly string[] Called = ["You called?", "I'm up! I'm up!", "Right here!"];
    static readonly string[] Entrances = ["Ta-da!", "I'm back!", "Did you miss me?"];
    // Every pose may turn idle, but few may turn into a wave.
    static readonly Step Straighten = new(Pose.Idle, From: 5, Speed: 9);
    static readonly string[] Sore = ["Ow! That HURTS! Hmph!", "Ouch! ...I meant to do that.", "Hmph! The floor moved!", "Owie! I'm NOT crying."];
    static readonly TimeSpan StartleCooldown = TimeSpan.FromSeconds(90), ChaseCooldown = TimeSpan.FromSeconds(30);
    TimeSpan? _startled, _chased;
    static readonly TimeSpan NudgeTime = TimeSpan.FromSeconds(3);
    readonly List<TimeSpan> _nudges = [];

    /// <summary>Call when the cursor comes near. True when Remy goes for it, or is startled if it lands on Remy first.</summary>
    public bool WantsToMeet(TimeSpan now)
    {
        if (!animator.IsResting || now - _startled < StartleCooldown || random.Next(3) != 0) return false;
        _startled = now;
        return true;
    }

    /// <summary>Call when a near cursor gets away. True when Remy feels like running after it, also straight after a tickle.</summary>
    public bool WantsToChase(TimeSpan now)
    {
        if (!(animator.IsResting || animator.Pose == Pose.Giggle) || now - _chased < ChaseCooldown || random.Next(2) != 0) return false;
        _chased = now;
        return true;
    }

    /// <summary>What a landing looks like. Empty when it was not far enough to matter.</summary>
    public Step[] Land(double drop, double screenHeight)
    {
        if (drop < screenHeight / 2) return [];
        // Otters mostly land on their feet.
        return random.Next(4) == 0 ? [new Step(Pose.Ouch, 3, Next(Sore))] : [new Step(Pose.Land)];
    }

    readonly Dictionary<Pose, TimeSpan> _started = [];
    Pose? _last;
    TimeSpan? _due, _previous;
    double _cpu;
    int _line;

    /// <summary>The user is working, or the computer is.</summary>
    public bool IsActive { get; private set; } = true;
    public bool IsBusy { get; private set; }

    /// <summary>Call every few seconds while Remy is visible. Returns true when a new activity starts.</summary>
    public bool Update(TimeSpan now, Signals signals)
    {
        var passed = now - (_previous ?? now);
        _previous = now;
        // After hours hidden, one reading must not count as hours of load.
        if (passed > TimeSpan.FromSeconds(5)) passed = TimeSpan.FromSeconds(5);
        _cpu += (signals.Cpu - _cpu) * (1 - Math.Exp(-passed / CpuMemory));
        IsBusy = _cpu > (IsBusy ? CalmBelow : BusyAbove);
        IsActive = IsBusy || signals.SinceInput < QuietAfter;

        if (!animator.IsResting)
        {
            _due = null;
            return false;
        }
        // Less often while the user works, so Remy does not distract.
        _due ??= now + TimeSpan.FromSeconds(IsActive && !IsBusy ? random.Next(8, 20) : random.Next(6, 20));
        if (now < _due) return false;
        _due = null;

        if (Pick(now) is not { } next || !animator.Play(next.Pose == Pose.Sit ? Sitting() : next.Steps)) return false;
        _started[next.Pose] = now;
        _last = next.Pose;
        return true;
    }

    Activity? Pick(TimeSpan now)
    {
        var options = Activities
            .Where(a => a.Pose != _last && (!_started.TryGetValue(a.Pose, out var at) || now - at >= a.Cooldown))
            .Select(a => (Activity: a, Weight: a.Pose == Pose.Focus ? (IsBusy ? FocusWeight : 0) : IsActive ? a.Active : a.Idle))
            .Where(o => o.Weight > 0)
            .ToList();
        int roll = random.Next(Math.Max(1, options.Sum(o => o.Weight)));
        foreach (var (activity, weight) in options)
            if ((roll -= weight) < 0) return activity;
        return null;
    }

    /// <summary>Handles a click on Remy. Returns something to say, or null.</summary>
    /// <param name="count">1 for a single click, more for the later ones of a double or triple click.</param>
    public string? Click(TimeSpan now, int count)
    {
        if (animator.Pose == Pose.Sleep)
        {
            // Counted here, because Windows only joins clicks half a second apart.
            _nudges.RemoveAll(at => now - at > NudgeTime);
            _nudges.Add(now);
            if (_nudges.Count < 3) return _nudges.Count == 1 ? Next(AsleepPats) : null;
            return Wake();
        }
        if (animator.Pose == Pose.Wake) return null;
        if (animator.Pose == Pose.Groom) return count == 1 ? Next(GroomPats) : null;
        if (animator.Pose == Pose.Pebbles)
        {
            animator.Play(new Step(Pose.Confused, 2));
            return Next(Dropped);
        }
        // Every further click keeps the laugh going.
        if (animator.Pose == Pose.Giggle) animator.Play(new Step(Pose.Giggle, From: 1));
        // It laughs whenever it stands or sits around, also just after a walk. Never in the middle of a trip or a conversation.
        else if (_talking is null && animator.Pose is Pose.Idle or Pose.Touch or Pose.Sit or Pose.Wave or Pose.Curious or Pose.Focus or Pose.Speak)
            animator.Play(new Step(Pose.Giggle));
        return count == 1 ? Next(AwakePats) : null;
    }

    /// <summary>Wakes Remy at once. Returns something to say when it was awake already, or null.</summary>
    public string? Wake()
    {
        if (animator.Pose == Pose.Wake) return null;
        if (animator.Pose != Pose.Sleep)
        {
            // Never cuts off something Remy is already doing, except sitting. The window code turns the jump into a real hop.
            if (animator.IsResting || animator.Pose == Pose.Sit)
            {
                int answer = random.Next(3);
                if (answer == 0) animator.Play(new Step(Pose.Jump));
                else animator.Play(Straighten, answer == 1 ? new Step(Pose.Curious) : new Step(Pose.Wave, 2));
            }
            return Next(Called);
        }
        _nudges.Clear();
        animator.Play(new Step(Pose.Wake, Speed: 2), new Step(Pose.Speak, 3, Next(Woken)));
        return null;
    }

    /// <summary>Holds a pose during a conversation, until called with another one or null. Call again after an interruption.</summary>
    public void Talk(Pose? pose)
    {
        if (pose is not { } wanted)
        {
            // Idle may still have the pose queued behind it.
            if (_talking is not null && (animator.Pose == _talking || animator.Pose == Pose.Idle)) animator.Play(new Step(Pose.Idle));
            _talking = null;
        }
        else if (animator.Pose == wanted) { }
        else if (animator.Pose == Pose.Sleep) animator.Play(new Step(Pose.Wake, Speed: 2));
        else if (animator.Play(new Step(wanted, 0)) || animator.Play(Straighten, new Step(wanted, 0))) _talking = wanted;
    }

    Pose? _talking;

    /// <summary>About 40 seconds of sitting: mostly still, with a blink, a look down or a swing of the legs now and then.</summary>
    public Step[] Sitting() =>
        [new(Pose.Sit, From: 5), .. Enumerable.Range(0, 14).Select(_ => new Step(Pose.Sit, From: random.Next(10) switch { 0 => 0, < 3 => 3, < 6 => 4, _ => 5 }))];

    /// <summary>For waking up on a window it did not fall asleep on.</summary>
    public void FindItselfHigh()
    {
        string line = Next(Lifted);
        // The last frames of the touch art jump back with wide eyes.
        animator.Play(Straighten with { Bubble = line }, new Step(Pose.Touch, Bubble: line, From: 4), Straighten with { Bubble = line }, new Step(Pose.Confused, 2, line));
    }

    /// <summary>Waves before Remy hides. Returns what to say.</summary>
    /// <param name="standing">False in the air, on a climb or in the user's hand, where it cannot wave.</param>
    public string Goodbye(bool standing)
    {
        if (animator.Pose == Pose.Sleep) return "zz... bye...";
        if (standing) animator.Play(Straighten, new Step(Pose.Wave, 3));
        return "Bye bye!";
    }

    /// <summary>Lands on its feet after dropping in, and waves. Returns what to say.</summary>
    public string Enter()
    {
        animator.Play(new Step(Pose.Land), Straighten, new Step(Pose.Wave, 2));
        return Next(Entrances);
    }

    string Next(string[] lines) => lines[_line++ % lines.Length];
}
