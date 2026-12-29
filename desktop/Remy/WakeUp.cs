namespace Remy;

public static class WakeUp
{
    static readonly string[] Morning =
    [
        "It's morning already? Great!", "Morning! I saved you a pebble.", "You're up! Me too. Mostly.",
        "Good morning! What's first?", "Mmm... five more... oh! Hi!",
    ];
    static readonly string[] Afternoon =
    [
        "Hey! How's your day going?", "Oh! You're here! Hi!", "Good afternoon! I had the best nap.",
        "Finally! I was getting bored.", "Hi hi! Did I miss anything?",
    ];
    static readonly string[] Evening =
    [
        "Good evening! Still working?", "Evening! Is it snack time?", "Oh, hi! The day went fast.",
        "Hello again! Cosy evening?", "You're here! Let's finish strong.",
    ];
    static readonly string[] Night =
    [
        "You're still awake? Let's take it easy.", "Shh... it's late. Hi, though!", "Night owl? I'm a night otter.",
        "It's so quiet. I like it.", "Late one? I'll keep you company.",
    ];

    /// <summary>
    /// Moves to the next line each day, so consecutive days always differ and nothing has to be saved.
    /// </summary>
    public static string Greeting(DateTime now)
    {
        var lines = now.Hour switch
        {
            >= 5 and < 12 => Morning,
            >= 12 and < 17 => Afternoon,
            >= 17 and < 22 => Evening,
            _ => Night,
        };
        return lines[DateOnly.FromDateTime(now).DayNumber % lines.Length];
    }

    public static Step[] Steps(DateTime now) =>
    [
        new(Pose.Sleep),
        new(Pose.Sleep, 2, "z z z"),
        new(Pose.Sleep),
        new(Pose.Wake),
        new(Pose.Speak, 5, Greeting(now)),
    ];
}
