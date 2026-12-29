namespace Remy;

public enum Pose
{
    Idle, RunRight, Wave, Jump, Sleep, Wake, Think, Speak, Confused,
    Ask, Focus, Curious, Sit, Climb, Hang, Groom, Pebbles,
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
        [Pose.RunRight] = new("run-right", Even(8, 90), [Pose.Idle, Pose.Jump, Pose.Climb]),
        [Pose.Wave] = new("wave", Even(4, 160), [Pose.Idle, Pose.Speak]),
        [Pose.Jump] = new("jump", Even(5, 110), [Pose.Idle, Pose.RunRight, Pose.Sit, Pose.Hang], CanInterrupt: false),
        // Waking is the only way out of sleep.
        [Pose.Sleep] = new("sleep", Even(6, 350), [Pose.Wake]),
        [Pose.Wake] = new("wake", [500, 350, 300, 300, 350, 400, 400, 500], [Pose.Idle, Pose.Speak], CanInterrupt: false),
        [Pose.Think] = new("think", Even(6, 220), [Pose.Idle, Pose.Speak, Pose.Confused]),
        [Pose.Speak] = new("speak", Even(6, 160), [Pose.Idle, Pose.Think, Pose.Wave, Pose.Ask]),
        [Pose.Confused] = new("confused", Even(6, 200), [Pose.Idle, Pose.Speak]),
        [Pose.Ask] = new("ask", Even(6, 220), [Pose.Idle, Pose.Think, Pose.Speak]),
        [Pose.Focus] = new("focus", Even(6, 180), ToIdle),
        [Pose.Curious] = new("curious", Even(6, 220), ToIdle),
        [Pose.Sit] = new("sit", Even(6, 240), [Pose.Idle, Pose.Jump, Pose.Hang]),
        [Pose.Climb] = new("climb", Even(6, 150), [Pose.Idle, Pose.Sit, Pose.Hang]),
        [Pose.Hang] = new("hang", Even(4, 260), [Pose.Idle, Pose.Climb, Pose.Jump]),
        [Pose.Groom] = new("groom", Even(8, 200), ToIdle),
        [Pose.Pebbles] = new("pebbles", Even(8, 200), ToIdle),
    };

    public static bool Allows(Pose from, Pose to) => from == to || All[from].Next.Contains(to);

    static int[] Even(int frames, int ms) => [.. Enumerable.Repeat(ms, frames)];
}

/// <param name="Loops">Times to play the clip; 0 repeats until something else is played.</param>
public sealed record Step(Pose Pose, int Loops = 1, string? Bubble = null);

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
    public int FrameMs => Clip.All[Pose].FrameMs[Frame];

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
        Frame = 0;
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
