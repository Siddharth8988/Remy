using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Remy;

/// <summary>An app from the Start menu.</summary>
/// <param name="Id">How Windows calls it.</param>
public sealed record App(string Name, string Id);

/// <summary>The parts of Windows that the tools use. Tests replace it with a pretend one.</summary>
public class Computer
{
    /// <summary>Where Remy searches.</summary>
    public virtual IReadOnlyList<string> Drives => [.. DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name)];

    /// <summary>The apps in the Start menu, without its web links, documents and installers. Takes about half a second.</summary>
    public virtual List<App> Apps()
    {
        var found = new List<App>();
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        foreach (dynamic item in shell.NameSpace("shell:AppsFolder").Items())
        {
            string name = item.Name, id = item.Path;
            bool isOther = id.Contains("://") || Path.GetExtension(id).ToLowerInvariant() is ".txt" or ".html" or ".htm" or ".chm" or ".pdf" or ".url" or ".rtf";
            if (!isOther && !name.StartsWith("Install", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase)) found.Add(new(name, id));
        }
        return found;
    }

    /// <summary>Opens something the way a double click would.</summary>
    /// <returns>Whether a window appeared or came to the front.</returns>
    public virtual bool Open(string target, CancellationToken stop)
    {
        var (before, front) = (WindowTracker.Titles().Select(w => w.Id).ToHashSet(), WindowTracker.Working());
        try { using var _ = Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
        // The user said no to a question from Windows, or nothing is set to open this type.
        catch (Win32Exception e) when (e.NativeErrorCode == 1223) { throw new AssistantException("Windows asked a question and the answer was no, so it did not open."); }
        catch (Win32Exception e) when (e.NativeErrorCode == 1155) { throw new AssistantException("Windows has no app that opens this type of file."); }
        return Wait(() => WindowTracker.Titles().Any(w => !before.Contains(w.Id) || (w.Id != front && w.Id == WindowTracker.Working())), 8, stop);
    }

    public virtual List<OpenWindow> Windows() => WindowTracker.Titles();

    /// <summary>Brings a window to the front. Windows can refuse this; the answer says whether it worked.</summary>
    public virtual bool Focus(IntPtr window, CancellationToken stop)
    {
        WindowTracker.BringForward(window);
        return Wait(() => WindowTracker.Working() == window, 2, stop);
    }

    public virtual void Recycle(string file) => RecycleBin.Take(file);

    static bool Wait(Func<bool> done, int seconds, CancellationToken stop)
    {
        for (long end = Environment.TickCount64 + seconds * 1000; Environment.TickCount64 < end; stop.WaitHandle.WaitOne(100))
        {
            stop.ThrowIfCancellationRequested();
            if (done()) return true;
        }
        return false;
    }
}
