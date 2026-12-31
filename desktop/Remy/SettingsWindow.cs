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
        // Typed, not pressed: a shortcut another app owns never reaches this window.
        var wake = new TextBox { Text = settings.WakeShortcut, Padding = new Thickness(3) };
        var hide = new TextBox { Text = settings.HideShortcut, Padding = new Thickness(3) };
        // Screen readers do not get these from the labels.
        AutomationProperties.SetName(wake, "Wake Remy");
        AutomationProperties.SetName(hide, "Hide or show Remy");
        var problem = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Firebrick, Margin = new Thickness(0, 10, 0, 0) };
        var ok = new Button { Content = "Save", IsDefault = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3) };
        // Escape also closes the window.
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 3, 8, 3), Margin = new Thickness(8, 0, 0, 0) };
        cancel.Click += (_, _) => Close();
        ok.Click += (_, _) =>
        {
            problem.Text = save(settings with { WakeShortcut = wake.Text.Trim(), HideShortcut = hide.Text.Trim() }, start.IsChecked == true);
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

    static TextBlock Small(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Brushes.DimGray, Margin = new Thickness(0, 4, 0, 0),
    };
}
