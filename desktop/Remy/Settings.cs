using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Remy;

/// <summary>What the user chose, kept as plain JSON. Starting with Windows is not here: the registry already remembers it.</summary>
public sealed record Settings
{
    public static readonly string DefaultFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Remy", "settings.json");
    // Refuses null, which would otherwise slip past the types. The encoder keeps "+" readable.
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, RespectNullableAnnotations = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Empty means no shortcut.</summary>
    public string WakeShortcut { get; init; } = "Ctrl+Alt+R";
    public string HideShortcut { get; init; } = "";

    /// <summary>Says what is wrong with these settings, or null.</summary>
    public string? Problem()
    {
        foreach (var text in new[] { WakeShortcut, HideShortcut })
            if (text != "" && Shortcut.Problem(text) is { } problem) return problem;
        return WakeShortcut != "" && HideShortcut != "" && Shortcut.Same(WakeShortcut, HideShortcut)
            ? "Waking and hiding need different shortcuts." : null;
    }

    /// <summary>Reads the file. A damaged one is kept as a backup and replaced with defaults.</summary>
    /// <param name="notice">Something the user should know, or null.</param>
    public static Settings Load(string file, out string? notice)
    {
        notice = null;
        var defaults = new Settings();
        try
        {
            if (!File.Exists(file)) return defaults;
            try
            {
                if (JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), Json) is { } read && read.Problem() is null) return read;
            }
            catch (JsonException) { }
            string backup = Path.ChangeExtension(file, $"damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            File.Move(file, backup);
            notice = $"The settings file was damaged, so Remy went back to the defaults. The old file is now {Path.GetFileName(backup)}.";
            defaults.Save(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            notice ??= $"Remy could not read its settings and uses the defaults for now. {e.Message}";
        }
        return defaults;
    }

    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        // Written beside it first, so a crash cannot leave half a file.
        File.WriteAllText(file + ".new", JsonSerializer.Serialize(this, Json));
        File.Move(file + ".new", file, true);
    }
}
