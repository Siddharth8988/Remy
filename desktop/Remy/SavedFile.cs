using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Remy;

/// <summary>Reads and writes the plain JSON files in %LOCALAPPDATA%\Remy.</summary>
public static class SavedFile
{
    // Refuses null, which would otherwise slip past the types. The encoder keeps "+" readable.
    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true, RespectNullableAnnotations = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string InFolder(string name) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Remy", name);

    /// <summary>Returns null when there is no usable file. A damaged one is kept as a backup. Throws when the file cannot be reached.</summary>
    /// <param name="backup">The new name of a damaged file, or null.</param>
    public static T? Read<T>(string file, Func<T, bool> isValid, out string? backup) where T : class
    {
        backup = null;
        if (!File.Exists(file)) return null;
        try
        {
            if (JsonSerializer.Deserialize<T>(File.ReadAllText(file), Json) is { } read && isValid(read)) return read;
        }
        catch (JsonException) { }
        string moved = Path.ChangeExtension(file, $"damaged-{DateTime.Now:yyyyMMdd-HHmmss}.json");
        File.Move(file, moved);
        backup = Path.GetFileName(moved);
        return null;
    }

    public static void Write<T>(string file, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        // Written beside it first, so a crash cannot leave half a file.
        File.WriteAllText(file + ".new", JsonSerializer.Serialize(value, Json));
        File.Move(file + ".new", file, true);
    }
}
