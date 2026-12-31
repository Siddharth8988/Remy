using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Rectangle = System.Drawing.Rectangle;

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
    static readonly Brush Paper = new SolidColorBrush(Color.FromRgb(0xf4, 0xf9, 0xff)), Line = new SolidColorBrush(Color.FromRgb(0xa9, 0xca, 0xf4));
    static readonly Geometry TailDown = Geometry.Parse("M0,0 L8,9 L16,0"), TailLeft = Geometry.Parse("M9,0 L0,8 L9,16"), TailRight = Geometry.Parse("M0,0 L9,8 L0,16");
    readonly Border _box;
    readonly TranslateTransform _tailSpot = new();
    readonly Path _tail;
    string? _said;

    public BubbleWindow()
    {
        Title = "Remy speech bubble";
        SizeToContent = SizeToContent.WidthAndHeight;
        _box = new Border
        {
            Background = Paper,
            BorderBrush = Line,
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(12, 7, 12, 8),
            // Windows enforces a minimum window width; short text should not stretch to it.
            HorizontalAlignment = HorizontalAlignment.Center,
            // Room to grow while popping, and for the tail.
            Margin = new Thickness(18, 8, 18, 8),
            Child = _text,
        };
        _tail = new Path
        {
            Fill = Paper, Stroke = Line, StrokeThickness = 2, RenderTransform = _tailSpot,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        Content = new Grid { RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = _scale, Children = { _box, _tail } };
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

    /// <summary>Turns the tail to Remy, from wherever the bubble is now.</summary>
    public void PointAt(Rectangle pet)
    {
        const double Edge = 2, Half = 8, Long = 9, Corner = 14;
        var bounds = Bounds;
        double scale = ActualWidth / bounds.Width;
        var box = new Rect((Point)VisualTreeHelper.GetOffset(_box), _box.RenderSize);
        double x = Math.Clamp((pet.X + pet.Width / 2.0 - bounds.X) * scale, box.Left + Corner + Half, Math.Max(box.Left + Corner + Half, box.Right - Corner - Half));
        // The head is in the upper part.
        double y = Math.Clamp((pet.Y + pet.Height * 0.3 - bounds.Y) * scale, box.Top + Half + Edge, Math.Max(box.Top + Half + Edge, box.Bottom - Half - Edge));
        // It covers the line around the bubble where the two meet.
        (_tail.Data, _tailSpot.X, _tailSpot.Y) = bounds.Bottom <= pet.Y + pet.Height / 4 ? (TailDown, x - Half, box.Bottom - Edge)
            : bounds.X + bounds.Width / 2 > pet.X + pet.Width / 2 ? (TailLeft, box.Left + Edge - Long, y - Half)
            : (TailRight, box.Right - Edge, y - Half);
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
