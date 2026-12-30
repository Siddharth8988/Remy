using System.Runtime.InteropServices;
using System.Windows.Automation;
using Rectangle = System.Drawing.Rectangle;

namespace Remy;

/// <summary>Finds where the app icons on every taskbar are. It reads positions only, not which apps they are.</summary>
public static class TaskbarIcons
{
    /// <summary>Asks Explorer, which can take a tenth of a second, so not for the UI thread. Empty when it cannot tell.</summary>
    public static List<Rectangle> Read()
    {
        try
        {
            var bars = AutomationElement.RootElement.FindAll(TreeScope.Children, new OrCondition(Class("Shell_TrayWnd"), Class("Shell_SecondaryTrayWnd")));
            return [.. bars.Cast<AutomationElement>()
                .SelectMany(bar => bar.FindAll(TreeScope.Descendants, Class("Taskbar.TaskListButtonAutomationPeer")).Cast<AutomationElement>())
                .Select(icon => icon.Current.BoundingRectangle)
                .Where(r => !r.IsEmpty)
                .Select(r => new Rectangle((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height))];
        }
        // Explorer can restart or change the taskbar while it is being read.
        catch (Exception e) when (e is ElementNotAvailableException or COMException or TimeoutException)
        {
            return [];
        }
    }

    static PropertyCondition Class(string name) => new(AutomationElement.ClassNameProperty, name);
}
