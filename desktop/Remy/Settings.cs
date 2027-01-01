using System.IO;

namespace Remy;

/// <summary>What the user chose, kept as plain JSON. Starting with Windows is not here: the registry already remembers it.</summary>
public sealed record Settings
{
    public static readonly string DefaultFile = SavedFile.InFolder("settings.json");

    /// <summary>Empty means no shortcut.</summary>
    public string WakeShortcut { get; init; } = "Ctrl+Alt+R";
    public string HideShortcut { get; init; } = "";
    public string ChatShortcut { get; init; } = "Ctrl+Alt+C";
    public string CancelShortcut { get; init; } = "Ctrl+Alt+X";

    /// <summary>The folders Remy may change files in, with approval. Empty until the user chooses some.</summary>
    public string[] Folders { get; init; } = [];

    string[] Used => [.. new[] { WakeShortcut, HideShortcut, ChatShortcut, CancelShortcut }.Where(s => s != "")];

    /// <summary>Says what is wrong with these settings, or null.</summary>
    public string? Problem()
    {
        var used = Used;
        if (used.Select(Shortcut.Problem).FirstOrDefault(p => p is not null) is { } problem) return problem;
        return used.FirstOrDefault(a => used.Count(b => Shortcut.Same(a, b)) > 1) is { } twice
            ? $"{twice} is used twice. Each action needs its own shortcut." : null;
    }

    /// <summary>Reads the file. A damaged one is kept as a backup and replaced with defaults.</summary>
    /// <param name="notice">Something the user should know, or null.</param>
    public static Settings Load(string file, out string? notice)
    {
        notice = null;
        var defaults = new Settings();
        try
        {
            // A shortcut used twice is not damage: a new default can match one that was chosen earlier.
            if (SavedFile.Read<Settings>(file, s => s.Folders.All(f => f is not null) && s.Used.All(u => Shortcut.Problem(u) is null), out var backup) is { } read) return read;
            if (backup is null) return defaults;
            notice = $"The settings file was damaged, so Remy went back to the defaults. The old file is now {backup}.";
            defaults.Save(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notice ??= $"Remy could not read its settings and uses the defaults for now. {e.Message}";
        }
        return defaults;
    }

    public void Save(string file) => SavedFile.Write(file, this);
}
