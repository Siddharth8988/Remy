using System.IO;
using System.IO.Enumeration;

namespace Remy;

public sealed record Found(string Path, bool IsFolder, DateTimeOffset Changed);

/// <summary>Looks through the drives by name when asked, which takes about a second. Keeps no index.</summary>
public static class FileSearch
{
    // Full of files that nobody looks for by name.
    static readonly HashSet<string> Skipped = new(StringComparer.OrdinalIgnoreCase)
    {
        "node_modules", "site-packages", "__pycache__", "AppData", "Windows", "ProgramData", "Program Files", "Program Files (x86)", "anaconda3", "miniconda3",
    };

    static readonly (string Names, string[] Endings)[] Types =
    [
        ("image picture photo", [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".heic", ".tif", ".tiff", ".svg"]), ("video movie", [".mp4", ".mkv", ".mov", ".avi", ".webm"]),
        ("song audio music", [".mp3", ".wav", ".flac", ".m4a", ".ogg"]), ("pdf", [".pdf"]), ("document", [".docx", ".doc", ".odt", ".rtf", ".pdf", ".txt", ".md"]),
        ("spreadsheet", [".xlsx", ".xls", ".ods", ".csv"]), ("presentation", [".pptx", ".ppt", ".odp"]),
    ];

    /// <summary>The endings of files that people call "image" or "videos", or null.</summary>
    public static string[]? TypeOf(string word) => Types.FirstOrDefault(t => t.Names.Split(' ').Any(n => word.Equals(n, StringComparison.OrdinalIgnoreCase) || word.Equals(n + "s", StringComparison.OrdinalIgnoreCase))).Endings;

    /// <summary>Everything whose name has all these words: exact names first, then the newest.</summary>
    /// <param name="endings">Only files of this type; then the words may be empty.</param>
    public static List<Found> Find(string words, IEnumerable<string> places, CancellationToken stop, string[]? endings = null)
    {
        // "*.pdf" is a way to say ".pdf".
        string[] parts = words.Replace("*", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 && endings is null) return [];
        var found = new List<Found>();
        foreach (var place in places)
            found.AddRange(new FileSystemEnumerable<Found>(place, (ref FileSystemEntry e) => new(e.ToFullPath(), e.IsDirectory, e.LastWriteTimeUtc),
                new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.Hidden })
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) =>
                {
                    stop.ThrowIfCancellationRequested();
                    if (endings is not null && (e.IsDirectory || !endings.Contains(Path.GetExtension(e.FileName).ToString(), StringComparer.OrdinalIgnoreCase))) return false;
                    foreach (var part in parts)
                        if (!e.FileName.Contains(part, StringComparison.OrdinalIgnoreCase)) return false;
                    return true;
                },
                // Links can lead in circles. OneDrive folders look a little like links but are not.
                ShouldRecursePredicate = (ref FileSystemEntry e) => !e.FileName.StartsWith(".") && !e.FileName.StartsWith("$") && !Skipped.Contains(e.FileName.ToString())
                    && ((e.Attributes & FileAttributes.ReparsePoint) == 0 || new DirectoryInfo(e.ToFullPath()).LinkTarget is null),
            });
        return [.. found.DistinctBy(f => f.Path).OrderByDescending(f => IsNamed(f, words)).ThenByDescending(f => f.Changed)];
    }

    /// <summary>Whether this is its whole name, with or without the ending.</summary>
    public static bool IsNamed(Found f, string name) => new[] { Path.GetFileName(f.Path), f.IsFolder ? "" : Path.GetFileNameWithoutExtension(f.Path) }.Contains(name.Trim(), StringComparer.OrdinalIgnoreCase);
}
