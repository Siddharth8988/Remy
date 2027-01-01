using System.IO;

namespace Remy;

/// <summary>What Remy did, tried and was refused, as plain lines with the newest last. Never what is in a file.</summary>
public sealed class ActionLog(string file)
{
    public static readonly string DefaultFile = SavedFile.InFolder("actions.log");
    const int Keep = 1000;

    /// <summary>Returns what went wrong, or null.</summary>
    public string? Write(string action, Risk? level, string what, string result)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            // Written beside it first, so a crash cannot lose the older lines.
            string[] lines = [.. (File.Exists(file) ? File.ReadAllLines(file) : []).TakeLast(Keep - 1),
                $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {action,-15}  level {(level is { } l ? (int)l : "-")}  {Line(what)}  ->  {Line(result)}"];
            File.WriteAllLines(file + ".new", lines);
            File.Move(file + ".new", file, true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return e.Message; }
    }

    /// <summary>One line, so that a name cannot pretend to be another entry.</summary>
    static string Line(string text)
    {
        string line = string.Concat(text.Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c));
        return line.Length > 600 ? line[..600] + "..." : line;
    }
}
