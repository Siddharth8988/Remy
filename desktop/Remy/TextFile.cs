using System.IO;
using System.Text;

namespace Remy;

/// <summary>Changes plain text files without touching their encoding, line ends or permissions.</summary>
public static class TextFile
{
    const int MaxSize = 1_000_000;

    /// <summary>What the file would say with this text added at the end.</summary>
    public static string Added(string file, string text)
    {
        string now = Read(file).Text, line = now.Contains('\n') && !now.Contains("\r\n") ? "\n" : "\r\n";
        return now + (now == "" || now.EndsWith('\n') ? "" : line) + text + line;
    }

    /// <summary>What the file would say with these words replaced. They must be in it exactly once.</summary>
    public static string Replaced(string file, string old, string with)
    {
        string now = Read(file).Text;
        int at = now.IndexOf(old, StringComparison.Ordinal);
        if (at < 0) throw new AssistantException($"I could not find \"{old}\" in {Path.GetFileName(file)}. It must match exactly, with the same capitals.");
        if (now.IndexOf(old, at + 1, StringComparison.Ordinal) >= 0) throw new AssistantException($"\"{old}\" is in {Path.GetFileName(file)} more than once. Tell me a few more words around it, so I change the right one.");
        return now[..at] + with + now[(at + old.Length)..];
    }

    public static void Write(string file, string text)
    {
        var encoding = Read(file).Encoding;
        // Written beside it first, so a crash cannot leave half a file. Replace keeps the permissions.
        string beside = $"{file}.{Guid.NewGuid():N}.new";
        try
        {
            File.WriteAllText(beside, text, encoding);
            File.Replace(beside, file, null);
        }
        finally { File.Delete(beside); }
    }

    static (string Text, Encoding Encoding) Read(string file)
    {
        string name = Path.GetFileName(file);
        if (new FileInfo(file).Length > MaxSize) throw new AssistantException($"{name} is too big for me to edit. My limit is 1 MB.");
        byte[] bytes = File.ReadAllBytes(file);
        Encoding encoding = bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => new UTF8Encoding(true, true),
            [0xFF, 0xFE, ..] => new UnicodeEncoding(false, true, true),
            [0xFE, 0xFF, ..] => new UnicodeEncoding(true, true, true),
            _ => new UTF8Encoding(false, true),
        };
        try
        {
            string text = encoding.GetString(bytes.AsSpan(encoding.Preamble.Length));
            if (!text.Contains('\0')) return (text, encoding);
        }
        catch (DecoderFallbackException) { }
        throw new AssistantException($"{name} is not a plain text file that I can read, so I can't edit it.");
    }
}
