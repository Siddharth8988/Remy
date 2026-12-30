using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Remy;

/// <summary>
/// Loads one image per pose: a single row of 192x208 cells, or 256x208 for the long
/// poses. A pose without an image gets numbered test frames, so artwork can arrive one pose at a time.
/// </summary>
public static class Sprites
{
    public const int CellWidth = 192, WideCell = 256, CellHeight = 208;

    public static Dictionary<Pose, ImageSource[]> Load(string folder) => Clip.All.ToDictionary(
        clip => clip.Key,
        clip =>
        {
            string file = Path.Combine(folder, clip.Value.File + ".png");
            int frames = clip.Value.FrameMs.Length;
            if (File.Exists(file)) return Cut(file, frames);
            return [.. Enumerable.Range(0, frames).Select(i => TestFrame(clip.Value.File, i, frames))];
        });

    /// <summary>The idle frames in two layers, so the eyes and nose can move. Made by art/cut_face.py; null when missing.</summary>
    public static (ImageSource[] Blank, ImageSource[] Features)? LoadFace(string folder)
    {
        string blank = Path.Combine(folder, "idle-blank.png"), features = Path.Combine(folder, "idle-features.png");
        int frames = Clip.All[Pose.Idle].FrameMs.Length;
        return File.Exists(blank) && File.Exists(features) ? (Cut(blank, frames), Cut(features, frames)) : null;
    }

    static ImageSource[] Cut(string file, int frames)
    {
        var row = new BitmapImage();
        row.BeginInit();
        row.CacheOption = BitmapCacheOption.OnLoad;
        row.UriSource = new Uri(Path.GetFullPath(file));
        row.EndInit();
        int width = row.PixelWidth == frames * WideCell ? WideCell : CellWidth;
        if (row.PixelWidth != frames * width || row.PixelHeight != CellHeight)
            throw new InvalidDataException(
                $"{file} is {row.PixelWidth}x{row.PixelHeight}; {frames} frames need {frames * CellWidth}x{CellHeight}.");
        return [.. Enumerable.Range(0, frames).Select(i =>
        {
            var cell = new CroppedBitmap(row, new Int32Rect(i * width, 0, width, CellHeight));
            cell.Freeze();
            return (ImageSource)cell;
        })];
    }

    static DrawingImage TestFrame(string name, int index, int frames)
    {
        var fur = new SolidColorBrush(Color.FromRgb(0xcb, 0xa6, 0x92));
        var ink = new SolidColorBrush(Color.FromRgb(0x65, 0x4f, 0x4a));
        FormattedText Text(string text, double size) => new(text, CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, new Typeface("Segoe UI Semibold"), size, ink, 1);

        var drawing = new DrawingGroup();
        using (var draw = drawing.Open())
        {
            // Fixes the frame size; fully transparent, so clicks still pass through.
            draw.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, CellWidth, CellHeight));
            double squash = 6 * (index % 2);
            draw.DrawRoundedRectangle(fur, new Pen(ink, 4), new Rect(20, 26 + squash, 152, 178 - squash), 70, 70);
            var label = Text(name, 26);
            draw.DrawText(label, new Point((CellWidth - label.Width) / 2, 72));
            var number = Text($"{index + 1}/{frames}", 40);
            draw.DrawText(number, new Point((CellWidth - number.Width) / 2, 104));
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
