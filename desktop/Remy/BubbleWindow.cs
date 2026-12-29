using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Remy;

/// <summary>The speech bubble. It never blocks a click.</summary>
public sealed class BubbleWindow : OverlayWindow
{
    static readonly Duration PopTime = TimeSpan.FromMilliseconds(180);

    readonly TextBlock _text = new()
    {
        FontSize = 14,
        MaxWidth = 200,
        TextWrapping = TextWrapping.Wrap,
        Foreground = new SolidColorBrush(Color.FromRgb(0x65, 0x4f, 0x4a)),
    };
    readonly ScaleTransform _scale = new(1, 1);
    string? _said;

    public BubbleWindow()
    {
        Title = "Remy speech bubble";
        SizeToContent = SizeToContent.WidthAndHeight;
        Content = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xf4, 0xf9, 0xff)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0xa9, 0xca, 0xf4)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 7, 12, 8),
            // Windows enforces a minimum window width; short text should not stretch to it.
            HorizontalAlignment = HorizontalAlignment.Center,
            // Room to grow while popping.
            Margin = new Thickness(18, 8, 18, 8),
            RenderTransformOrigin = new Point(0.5, 0.5),
            RenderTransform = _scale,
            Child = _text,
        };
    }

    protected override bool IgnoresMouse => true;

    /// <summary>Shows the text, or pops the bubble when it is null.</summary>
    public void Say(string? text)
    {
        if (text == _said) return;
        _said = text;
        if (text is null)
        {
            Pop();
            return;
        }
        // Clears a pop that is still running.
        BeginAnimation(OpacityProperty, null);
        Grow(null);
        _text.Text = text;
        Show();
        UpdateLayout();
    }

    /// <summary>Removes the bubble at once.</summary>
    public void Dismiss()
    {
        _said = null;
        Hide();
    }

    void Pop()
    {
        Grow(new DoubleAnimation(1.2, PopTime));
        var fade = new DoubleAnimation(0, PopTime);
        fade.Completed += (_, _) => { if (_said is null) Hide(); };
        BeginAnimation(OpacityProperty, fade);
    }

    void Grow(DoubleAnimation? animation)
    {
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }
}
