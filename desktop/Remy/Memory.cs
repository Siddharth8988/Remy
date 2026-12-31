using System.IO;
using System.Text.RegularExpressions;

namespace Remy;

/// <summary>
/// The facts the user asked Remy to keep, as a plain JSON list. Read again every time, so that an
/// unreadable file is never mistaken for an empty one and overwritten.
/// </summary>
public sealed class Memory(string file)
{
    public static readonly string DefaultFile = SavedFile.InFolder("memory.json");
    /// <summary>All facts go along with every question, so they must stay small.</summary>
    public const int MaxLength = 2000;

    /// <summary>Returns the facts, or throws an AssistantException that says why not.</summary>
    public string[] Read() => Guard("read", () =>
    {
        var facts = SavedFile.Read<string[]>(file, f => f.All(fact => fact is not null), out var backup);
        return backup is null ? facts ?? [] : throw new AssistantException($"My memory file was damaged, so I started a new one. The old file is now {backup}.");
    });

    public void Save(IEnumerable<string> facts) => Guard("save", () =>
    {
        SavedFile.Write(file, facts.Select(f => f.Trim()).Where(f => f != "").ToArray());
        return true;
    });

    public void Add(string fact)
    {
        string[] facts = [.. Read(), fact];
        if (facts.Sum(f => f.Length + 1) > MaxLength) throw new AssistantException("My memory is full. Open Memory and remove something first.");
        Save(facts);
    }

    /// <summary>What to keep from "remember that ...", or null when the text asks for something else.</summary>
    public static string? Request(string text)
    {
        var match = Regex.Match(text.Trim(), @"^(please\s+)?remember\b(?!\s+when\b)(?>(\s+that\b)?)[\s:,]+(?<fact>.*[^?\s])$", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        // The editor shows one fact per line.
        return match.Success ? Regex.Replace(match.Groups["fact"].Value, @"\s+", " ") : null;
    }

    static T Guard<T>(string what, Func<T> work)
    {
        try { return work(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new AssistantException($"I could not {what} my memory. {e.Message}");
        }
    }
}
