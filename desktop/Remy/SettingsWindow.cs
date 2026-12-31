using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace Remy;

/// <summary>An ordinary window that can take focus, unlike Remy's own.</summary>
public sealed class SettingsWindow : Window
{
    /// <param name="save">Gets the new settings and whether to start with Windows. Returns what went wrong, or null.</param>
    public SettingsWindow(Settings settings, bool startsWithWindows, Func<Settings, bool, string?> save)
    {
        Title = "Remy settings";
        Width = 380;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var start = new CheckBox { Content = "_Start with Windows", IsChecked = startsWithWindows };
        var wake = Keys("Wake Remy", settings.WakeShortcut);
        var hide = Keys("Hide or show Remy", settings.HideShortcut);
        var chat = Keys("Chat with Remy", settings.ChatShortcut);
        var stop = Keys("Stop a reply", settings.CancelShortcut);
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick, Margin = new Thickness(0, 10, 0, 0) };
        var ok = new Button { Content = "Save", IsDefault = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3) };
        // Escape also closes the window.
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => Close();
        ok.Click += (_, _) =>
        {
            problem.Text = save(settings with
            {
                WakeShortcut = wake.Text.Trim(), HideShortcut = hide.Text.Trim(), ChatShortcut = chat.Text.Trim(), CancelShortcut = stop.Text.Trim(),
            }, start.IsChecked == true);
            if (string.IsNullOrEmpty(problem.Text)) Close();
        };

        Content = new StackPanel
        {
            Margin = new Thickness(16),
            Children =
            {
                start,
                Small($"Starts {Startup.Target}"),
                new Label { Content = "_Wake Remy", Target = wake, Padding = new Thickness(0, 12, 0, 3) },
                wake,
                new Label { Content = "_Hide or show Remy", Target = hide, Padding = new Thickness(0, 10, 0, 3) },
                hide,
                new Label { Content = "_Chat with Remy", Target = chat, Padding = new Thickness(0, 10, 0, 3) },
                chat,
                new Label { Content = "Stop a _reply", Target = stop, Padding = new Thickness(0, 10, 0, 3) },
                stop,
                Small("Type the shortcut, like Ctrl+Alt+R. Leave it empty for none."),
                problem,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                    Margin = new Thickness(0, 12, 0, 0), Children = { ok, cancel },
                },
            },
        };
    }

    /// <summary>Typed, not pressed: a shortcut another app owns never reaches this window.</summary>
    static TextBox Keys(string name, string shortcut)
    {
        var box = new TextBox { Text = shortcut, Padding = new Thickness(3) };
        // Screen readers do not get this from the label.
        AutomationProperties.SetName(box, name);
        return box;
    }

    static TextBlock Small(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Brushes.DimGray, Margin = new Thickness(0, 4, 0, 0),
    };
}
