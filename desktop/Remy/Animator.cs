namespace Remy;

public enum Pose
{
    Idle, RunRight, Wave, Jump, Sleep, Wake, Think, Speak, Confused,
    Ask, Focus, Curious, Sit, Climb, Hang, Groom, Pebbles, Touch, Giggle, AllFours,
    Peek, Hold, Scruff, Land, Ouch, Lean, Over, Tap,
}

/// <summary>How one pose plays: its sprite file, the time each frame shows, and what may follow.</summary>
/// <param name="CanInterrupt">False when stopping halfway would look broken.</param>
public sealed record Clip(string File, int[] FrameMs, Pose[] Next, bool CanInterrupt = true)
{
    static readonly Pose[] ToIdle = [Pose.Idle];

    // File names and frame counts must match the table in art/CHARACTER.md.
    public static readonly IReadOnlyDictionary<Pose, Clip> All = new Dictionary<Pose, Clip>
    {
        // Frames 3 to 5 are the blink; the long holds keep it to one every few seconds.
        [Pose.Idle] = new("idle", [1600, 700, 90, 130, 90, 900], [.. Enum.GetValues<Pose>().Where(p => p != Pose.Wake)]),
        [Pose.RunRight] = new("run-right", Even(8, 90), [Pose.Idle, Pose.Jump, Pose.Climb, Pose.Lean, Pose.Tap, Pose.Peek, Pose.AllFours]),
        [Pose.AllFours] = new("all-fours", Even(8, 90), [Pose.Idle, Pose.Jump, Pose.Climb, Pose.Lean, Pose.Tap, Pose.Peek, Pose.RunRight]),
        [Pose.Wave] = new("wave", Even(4, 160), [Pose.Idle, Pose.Speak, Pose.Giggle]),
        // Holds the way down until Remy lands, however far that is.
        [Pose.Jump] = new("jump", [80, 160, 220, 5000, 110], [Pose.Idle, Pose.RunRight, Pose.Sit, Pose.Hang, Pose.Climb, Pose.AllFours, Pose.Land, Pose.Ouch, Pose.Over]),
        // Waking is the only way out of sleep.
        [Pose.Sleep] = new("sleep", Even(6, 350), [Pose.Wake]),
        [Pose.Wake] = new("wake", [700, 500, 600, 1100, 1300, 1200, 500, 500], [Pose.Idle, Pose.Speak], CanInterrupt: false),
        [Pose.Think] = new("think", Even(6, 220), [Pose.Idle, Pose.Speak, Pose.Confused, Pose.Ask]),
        [Pose.Speak] = new("speak", Even(6, 160), [Pose.Idle, Pose.Think, Pose.Wave, Pose.Ask, Pose.Giggle]),
        [Pose.Confused] = new("confused", Even(6, 200), [Pose.Idle, Pose.Speak]),
        [Pose.Ask] = new("ask", Even(6, 220), [Pose.Idle, Pose.Think, Pose.Speak, Pose.Confused]),
        [Pose.Focus] = new("focus", Even(6, 180), [Pose.Idle, Pose.Giggle]),
        [Pose.Curious] = new("curious", [400, 250, 900, 900, 250, 600], [Pose.Idle, Pose.Giggle]),
        [Pose.Peek] = new("peek", [500, 400, 500, 300, 600, 500], [Pose.Idle, Pose.RunRight, Pose.AllFours]),
        // Looking around the side of a window with the cheek on its edge, or over its top. The window code adds the two paws.
        [Pose.Lean] = new("lean", [1200, 900, 500, 700], ToIdle),
        [Pose.Over] = new("over", [1200, 900, 500, 700], ToIdle),
        // Lies down on its stomach and rests, reaches over the edge, pats a taskbar icon three times, and gets up. Plays once.
        [Pose.Tap] = new("tap", [200, 500, 600, 300, 220, 180, 300, 180, 300, 180, 900, 220, 450, 200], ToIdle),
        // Swings its legs, looks down, blinks, sits still. Behaviour starts it at different frames, so it never looks like a loop.
        [Pose.Sit] = new("sit", [260, 260, 260, 1300, 170, 2200], [Pose.Idle, Pose.Jump, Pose.Hang, Pose.Giggle]),
        [Pose.Climb] = new("climb", Even(6, 150), [Pose.Idle, Pose.Jump, Pose.Sit, Pose.Hang]),
        [Pose.Hang] = new("hang", Even(4, 260), [Pose.Idle, Pose.Climb, Pose.Jump]),
        [Pose.Groom] = new("groom", [400, 180, 180, 220, 150, 150, 150, 600], ToIdle),
        [Pose.Touch] = new("touch", [200, 250, 250, 400, 700, 500], [Pose.Idle, Pose.Giggle]),
        // Paws up, laughing, calming down.
        [Pose.Giggle] = new("giggle", [120, 1100, 350], [Pose.Idle, Pose.AllFours]),
        // Picked up: holding on to the cursor, or dangling by the scruff like a kitten.
        [Pose.Hold] = new("hold", Even(4, 260), ToIdle),
        [Pose.Scruff] = new("scruff", Even(4, 300), ToIdle),
        [Pose.Land] = new("land", [120, 180, 250, 250], ToIdle),
        [Pose.Ouch] = new("ouch", Even(6, 250), ToIdle),
        [Pose.Pebbles] = new("pebbles", Even(8, 200), [Pose.Idle, Pose.Confused]),
    };

    // The user can pick Remy up, or the ground vanish, at any time. Only sleeping and waking carry on regardless.
    public static bool Allows(Pose from, Pose to) => from == to || All[from].Next.Contains(to)
        || (to is Pose.Jump or Pose.Hold or Pose.Scruff && from is not (Pose.Sleep or Pose.Wake));

    static int[] Even(int frames, int ms) => [.. Enumerable.Repeat(ms, frames)];
}

/// <param name="Loops">Times to play the clip; 0 repeats until something else is played.</param>
/// <param name="Speed">2 plays it twice as fast.</param>
/// <param name="From">First frame of the first loop, to skip a slow start.</param>
public sealed record Step(Pose Pose, int Loops = 1, string? Bubble = null, int From = 0, int Speed = 1);

/// <summary>Decides which frame shows. The caller owns the clock, so pausing is just not calling Advance.</summary>
public sealed class Animator
{
    static readonly Step Rest = new(Pose.Idle, 0);

    readonly Queue<Step> _next = new();
    Step _step = Rest;
    int _loops;

    public Pose Pose => _step.Pose;
    /// <summary>True when idle with nothing queued.</summary>
    public bool IsResting => ReferenceEquals(_step, Rest);
    public string? Bubble => _step.Bubble;
    public int Frame { get; private set; }
    public int FrameMs => Clip.All[Pose].FrameMs[Frame] / _step.Speed;

    /// <summary>Starts in the first step, whatever pose it is.</summary>
    public Animator(params Step[] steps)
    {
        if (steps.Length == 0) return;
        if (!IsValid(steps[0].Pose, steps)) throw new ArgumentException("The poses cannot follow each other.", nameof(steps));
        Begin(steps);
    }

    /// <summary>
    /// Replaces what is playing, then returns to idle. Returns false and changes nothing if
    /// the current pose must finish first or any pose cannot follow the one before it.
    /// </summary>
    public bool Play(params Step[] steps)
    {
        if (steps.Length == 0 || !Clip.All[Pose].CanInterrupt || !IsValid(Pose, steps)) return false;
        Begin(steps);
        return true;
    }

    /// <summary>Back to idle from any pose, even sleep. Only for while Remy is hidden, where nobody sees the cut.</summary>
    public void Reset()
    {
        _next.Clear();
        Start(Rest);
    }

    /// <summary>Moves on one frame. Call when the current frame has shown for FrameMs.</summary>
    public void Advance()
    {
        if (++Frame < Clip.All[Pose].FrameMs.Length) return;
        Frame = 0;
        if (_step.Loops == 0 || ++_loops < _step.Loops) return;
        Start(_next.TryDequeue(out var step) ? step : Rest);
    }

    void Begin(Step[] steps)
    {
        _next.Clear();
        foreach (var step in steps[1..]) _next.Enqueue(step);
        Start(steps[0]);
    }

    void Start(Step step)
    {
        _step = step;
        _loops = 0;
        Frame = step.From;
    }

    static bool IsValid(Pose from, Step[] steps)
    {
        for (int i = 0; i < steps.Length; i++)
        {
            bool last = i == steps.Length - 1;
            if (!Clip.Allows(from, steps[i].Pose)) return false;
            // Nothing after an endless step would ever play.
            if (steps[i].Loops < 0 || (steps[i].Loops == 0 && !last)) return false;
            from = steps[i].Pose;
            if (last && steps[i].Loops > 0 && !Clip.Allows(from, Pose.Idle)) return false;
        }
        return true;
    }
}
