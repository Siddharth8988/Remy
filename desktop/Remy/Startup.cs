using System.IO;
using Microsoft.Win32;

namespace Remy;

/// <summary>Starting with Windows, through this user's Run list in the registry.</summary>
public static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Remy";

    /// <summary>The copy that is running now.</summary>
    public static string Target => Path.Combine(AppContext.BaseDirectory, "Remy.exe");

    // shortcut: does not see when Task Manager has switched the entry off, because that format is undocumented; read StartupApproved if it confuses people.
    public static bool IsOn(string key = RunKey)
    {
        using var run = Registry.CurrentUser.OpenSubKey(key);
        return run?.GetValue(Name) is not null;
    }

    public static void Set(bool on, string key = RunKey)
    {
        using var run = Registry.CurrentUser.CreateSubKey(key);
        if (on) run.SetValue(Name, $"\"{Target}\"");
        else run.DeleteValue(Name, false);
    }
}
