using System.IO;
using Remy;

/// <summary>A pretend Windows: it only writes down what it was asked to do.</summary>
sealed class FakeComputer(string drive) : Computer
{
    public List<string> Opened { get; } = [];
    public List<string> Recycled { get; } = [];
    public List<IntPtr> Focused { get; } = [];
    public List<App> StartMenu { get; } = [new("Google Chrome", "Chrome"), new("Visual Studio Code", "Code"), new("Word", "Word"), new("Git Bash", "GitBash"), new("Git GUI", "GitGui")];
    public List<OpenWindow> OpenWindows { get; } = [new(1, "Inbox - Google Chrome", "chrome"), new(2, "plan.md - Editor", "editor"), new(3, "todo.md - Editor", "editor")];
    /// <summary>How long Windows takes, and whether a window shows up.</summary>
    public TimeSpan Delay { get; set; }
    public bool Works { get; set; } = true;

    public override IReadOnlyList<string> Drives => [drive];
    public override List<App> Apps() => StartMenu;
    public override List<OpenWindow> Windows() => OpenWindows;
    public override bool Open(string target, CancellationToken stop) { Thread.Sleep(Delay); Opened.Add(target); return Works; }
    public override bool Focus(IntPtr window, CancellationToken stop) { Focused.Add(window); return Works; }
    public override void Recycle(string file) { Thread.Sleep(Delay); Recycled.Add(file); File.Delete(file); }
}
