using System.Drawing;
using System.IO;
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

        using var icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        using var menu = new Forms.ContextMenuStrip();
        var toggle = menu.Items.Add("Hide Remy");
        toggle.Click += (_, _) => pet.ToggleVisible();
        menu.Opening += (_, _) => toggle.Text = pet.HiddenByUser ? "Show Remy" : "Hide Remy";
        menu.Items.Add("Exit").Click += (_, _) => app.Shutdown();
        using var tray = new Forms.NotifyIcon { Icon = icon, Text = "Remy", ContextMenuStrip = menu, Visible = true };

        // Diagnostics: Remy.exe --log <file>
        if (args is ["--log", var log])
            pet.Log = line => File.AppendAllText(log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}\n");

        pet.Show();
        // Diagnostics: Remy.exe --measure <file>
        if (args is ["--measure", var file])
            app.Startup += async (_, _) => { await pet.MeasureAsync(file); app.Shutdown(); };
        app.Run();
    }
}
