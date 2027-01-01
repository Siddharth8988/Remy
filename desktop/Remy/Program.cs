using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

namespace Remy;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        using var single = new Mutex(true, @"Local\Remy.DesktopPet", out bool first);
        if (!first) return;

        var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        // These windows are tiny; drawing on the CPU halves memory use and costs no more time.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        var pet = new PetWindow();
        var settings = Settings.Load(Settings.DefaultFile, out var notice);
        using var ollama = new Ollama();
        var tools = new Tools(new Computer(), () => settings.Folders, new ActionLog(ActionLog.DefaultFile));
        var chat = new ChatWindow(pet, ollama, new Memory(Memory.DefaultFile), tools);
        using var hotkeys = new Hotkeys(pet.Wake, pet.ToggleVisible, chat.Open, chat.CancelReply);
        string? UseShortcuts(Settings s) => hotkeys.Set(s.WakeShortcut, s.HideShortcut, s.ChatShortcut, s.CancelShortcut);

        string? Save(Settings next, bool startWithWindows)
        {
            if ((next.Problem() ?? next.Folders.Select(Paths.FolderProblem).FirstOrDefault(p => p is not null) ?? UseShortcuts(next)) is { } problem)
            {
                UseShortcuts(settings);
                return problem;
            }
            try
            {
                next.Save(Settings.DefaultFile);
                Startup.Set(startWithWindows);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
            {
                UseShortcuts(settings);
                return $"The settings could not be saved. {e.Message}";
            }
            settings = next;
            return null;
        }

        SettingsWindow? window = null;
        void OpenSettings()
        {
            if (window is null)
            {
                window = new SettingsWindow(settings, Startup.IsOn(), Save);
                window.Closed += (_, _) => window = null;
                window.Show();
            }
            window.Activate();
        }

        using var icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        using var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Chat...").Click += (_, _) => chat.Open();
        var toggle = menu.Items.Add("Hide Remy");
        toggle.Click += (_, _) => pet.ToggleVisible();
        menu.Opening += (_, _) => toggle.Text = pet.HiddenByUser ? "Show Remy" : "Hide Remy";
        menu.Items.Add("Settings...").Click += (_, _) => OpenSettings();
        var showLog = menu.Items.Add("Action log...");
        menu.Items.Add("Exit").Click += (_, _) => app.Shutdown();
        using var tray = new Forms.NotifyIcon { Icon = icon, Text = "Remy", ContextMenuStrip = menu, Visible = true };

        showLog.Click += (_, _) =>
        {
            string problem = "Remy has not done anything on this PC yet.";
            try
            {
                if (File.Exists(ActionLog.DefaultFile))
                {
                    using var _ = Process.Start(new ProcessStartInfo("notepad.exe", $"\"{ActionLog.DefaultFile}\"") { UseShellExecute = true });
                    return;
                }
            }
            catch (Win32Exception e) { problem = $"The action log could not be opened. {e.Message}"; }
            tray.ShowBalloonTip(5_000, "Remy", problem, Forms.ToolTipIcon.Info);
        };

        // Diagnostics: Remy.exe --log <file>
        if (args is ["--log", var log])
            pet.Log = line => File.AppendAllText(log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}\n");

        pet.Show();
        // Registered first; a shortcut used twice still works for the first of the two.
        var taken = UseShortcuts(settings);
        notice = string.Join("\n", new[] { notice, settings.Problem() ?? taken }.OfType<string>());
        if (notice != "") tray.ShowBalloonTip(10_000, "Remy", notice, Forms.ToolTipIcon.Warning);
        // Diagnostics: Remy.exe --measure <file>
        if (args is ["--measure", var file])
            app.Startup += async (_, _) => { await pet.MeasureAsync(file); app.Shutdown(); };
        app.Run();
    }
}
