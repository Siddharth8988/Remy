using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace Remy;

/// <summary>Decides which paths Remy may use at all, and which files it may change. Every refusal is an AssistantException.</summary>
public static class Paths
{
    // Never changed, even inside a folder the user chose, unless that folder lies in there itself. The last one is Remy.
    static readonly string[] Protected = [.. new[]
    {
        Environment.GetFolderPath(Environment.SpecialFolder.Windows), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData"), AppContext.BaseDirectory,
    }.Where(p => p != "").Select(Path.TrimEndingDirectorySeparator)];

    // Windows opens these as devices, whatever the ending.
    static readonly Regex Device = new(@"^(con|prn|aux|nul|conin\$|conout\$|(com|lpt)[0-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>One plain file or folder name, without a folder in front.</summary>
    public static string Name(string name)
    {
        if (name.Any(c => c is '\u061c' or '\u200e' or '\u200f' or (>= '\u202a' and <= '\u202e') or (>= '\u2066' and <= '\u2069')))
            throw new AssistantException("That name has hidden characters that make it look different from what it is, so I left it alone.");
        if (name.Length is 0 or > 200 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name != name.Trim() || name.EndsWith('.') || Device.IsMatch(name))
            throw new AssistantException($"\"{Short(name)}\" is not a name I can use for a file or folder.");
        return name;
    }

    /// <summary>A full path on a drive in this PC, without tricks such as "..", network addresses or hidden streams.</summary>
    public static string Full(string text)
    {
        string path = text.Trim().Replace('/', '\\');
        if (!IsFull(path) || path.Length > 250) throw new AssistantException($"\"{Short(text)}\" is not a path I can use. I need a full one, like E:\\Projects\\notes.txt.");
        path = path.TrimEnd('\\');
        if (path.Length > 2)
            foreach (var part in path[3..].Split('\\')) Name(part);
        if (new DriveInfo(path[..1]).DriveType != DriveType.Fixed) throw new AssistantException($"I only work with the drives inside this PC, and {path[..2]} is not one of them.");
        // Also turns short names such as PROGRA~1 into the real ones.
        return Path.GetFullPath(path + (path.Length == 2 ? "\\" : ""));
    }

    public static bool IsFull(string text) => Regex.IsMatch(text, @"^[A-Za-z]:([\\/]|$)");

    /// <summary>A file, or the place for a new one, that the user allowed Remy to change.</summary>
    /// <param name="folders">The folders the user chose.</param>
    public static string Changeable(string text, IReadOnlyList<string> folders)
    {
        if (folders.Count == 0) throw new AssistantException("You have not chosen any folders I may change yet. Open Settings from my tray icon and add one.");
        string path = Full(text);
        // The closest one.
        string? home = folders.Where(f => Inside(path, f)).MaxBy(f => f.Length);
        if (home is null) throw new AssistantException($"{path} is outside the folders I may change. You can add its folder in Settings.");
        if (Protected.Any(p => Inside(path, p) && !Inside(home, p))) throw new AssistantException($"{path} belongs to Windows, an app or me, so I don't change it.");
        if (Path.GetRelativePath(home, path).Split('\\').SkipLast(1).Any(part => part.StartsWith('.')))
            throw new AssistantException($"{path} is in a folder that programs use for themselves, so I don't change it.");
        for (string? part = path; part is not null; part = Path.GetDirectoryName(part))
            if (new FileInfo(part).LinkTarget is not null) throw new AssistantException($"{part} is a link to another place, so I don't change anything through it.");
        if (File.Exists(path) && (File.GetAttributes(path) & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReadOnly)) != 0)
            throw new AssistantException($"{path} is hidden or write-protected, so I don't change it.");
        return path;
    }

    /// <summary>What is wrong with a folder the user wants to allow, or null.</summary>
    public static string? FolderProblem(string folder)
    {
        try
        {
            string path = Full(folder);
            if (!Directory.Exists(path)) return $"The folder {folder} does not exist.";
            return Protected.Any(p => Same(path, p) || Inside(path, p)) ? $"{folder} belongs to Windows, an app or Remy. Please choose another folder." : null;
        }
        catch (AssistantException e) { return e.Message; }
    }

    public static bool Inside(string path, string folder) => path.StartsWith(Path.TrimEndingDirectorySeparator(folder.Replace('/', '\\')).TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);

    public static bool Same(string a, string b) => string.Equals(Path.TrimEndingDirectorySeparator(a), Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The folder behind an everyday name such as "downloads", or null.</summary>
    public static string? Known(string name) => name.ToLowerInvariant() switch
    {
        "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "pictures" or "photos" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        "videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "downloads" => SHGetKnownFolderPath(new("374DE290-123F-4565-9164-39C4925E467B"), 0, 0),
        _ => null,
    };

    static string Short(string text) => text.Length > 80 ? text[..80] + "..." : text;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern string SHGetKnownFolderPath(in Guid folder, uint flags, nint token);
}
