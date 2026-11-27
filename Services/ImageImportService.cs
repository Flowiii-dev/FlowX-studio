using System.IO;
using System.Globalization;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace flowX.Services;

public static class ImageImportService
{
    public static string? PickImage()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = "Import a crosshair image",
            Filter = "Crosshair images|*.png;*.svg|PNG image|*.png|SVG vector image|*.svg",
            CheckFileExists = true,
            Multiselect = false
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public static BitmapSource Load(string path)
    {
        if (string.Equals(Path.GetExtension(path), ".svg", StringComparison.OrdinalIgnoreCase)) return LoadSvg(path);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(Path.GetFullPath(path));
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static BitmapSource LoadSvg(string path)
    {
        var document = XDocument.Load(path);
        var root = document.Root ?? throw new InvalidDataException("The SVG file has no root element.");
        var viewBox = (string?)root.Attribute("viewBox");
        var values = viewBox?.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        var width = values?.Length == 4 ? values[2] : ParseSize((string?)root.Attribute("width"), 128);
        var height = values?.Length == 4 ? values[3] : ParseSize((string?)root.Attribute("height"), 128);
        var minX = values?.Length == 4 ? values[0] : 0;
        var minY = values?.Length == 4 ? values[1] : 0;
        if (width <= 0 || height <= 0) throw new InvalidDataException("The SVG dimensions must be positive.");

        var group = new DrawingGroup();
        var scale = Math.Min(256 / width, 256 / height);
        var offsetX = (256 - width * scale) / 2 - minX * scale;
        var offsetY = (256 - height * scale) / 2 - minY * scale;
        group.Transform = new MatrixTransform(new Matrix(scale, 0, 0, scale, offsetX, offsetY));
        foreach (var element in root.Descendants())
        {
            var geometry = GeometryFor(element);
            if (geometry is null) continue;
            var fillText = (string?)element.Attribute("fill") ?? (string?)root.Attribute("fill") ?? "black";
            var strokeText = (string?)element.Attribute("stroke");
            var fill = fillText == "none" ? null : ParseBrush(fillText);
            var stroke = string.IsNullOrWhiteSpace(strokeText) || strokeText == "none" ? null : new Pen(ParseBrush(strokeText), ParseSize((string?)element.Attribute("stroke-width"), 1));
            group.Children.Add(new GeometryDrawing(fill, stroke, geometry));
        }
        if (group.Children.Count == 0) throw new InvalidDataException("The SVG has no supported visible shapes.");
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawDrawing(group);
        var bitmap = new RenderTargetBitmap(256, 256, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static Geometry? GeometryFor(XElement element)
    {
        var name = element.Name.LocalName;
        try
        {
            switch (name)
            {
                case "path":
                    var d = (string?)element.Attribute("d");
                    return string.IsNullOrWhiteSpace(d) ? null : Geometry.Parse(d);
                case "rect":
                    var x = Num(element, "x"); var y = Num(element, "y");
                    var w = Num(element, "width"); var h = Num(element, "height");
                    return w > 0 && h > 0 ? new RectangleGeometry(new Rect(x, y, w, h)) : null;
                case "circle":
                    return new EllipseGeometry(new Point(Num(element, "cx"), Num(element, "cy")), Num(element, "r"), Num(element, "r"));
                case "ellipse":
                    return new EllipseGeometry(new Point(Num(element, "cx"), Num(element, "cy")), Num(element, "rx"), Num(element, "ry"));
                case "line":
                    return new LineGeometry(new Point(Num(element, "x1"), Num(element, "y1")), new Point(Num(element, "x2"), Num(element, "y2")));
                case "polygon":
                case "polyline":
                    var raw = (string?)element.Attribute("points");
                    if (string.IsNullOrWhiteSpace(raw)) return null;
                    var numbers = raw.Split(new[] { ' ', ',', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
                    var figure = new PathFigure();
                    if (numbers.Length >= 2)
                    {
                        figure.StartPoint = new Point(numbers[0], numbers[1]);
                        for (var i = 2; i + 1 < numbers.Length; i += 2) figure.Segments.Add(new LineSegment(new Point(numbers[i], numbers[i + 1]), true));
                        figure.IsClosed = name == "polygon";
                        var path = new PathGeometry(); path.Figures.Add(figure); return path;
                    }
                    return null;
                default: return null;
            }
        }
        catch { return null; }
    }

    private static SolidColorBrush ParseBrush(string value)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)!);
        brush.Freeze();
        return brush;
    }
    private static double Num(XElement element, string name) => ParseSize((string?)element.Attribute(name), 0);
    private static double ParseSize(string? text, double fallback)
    {
        if (string.IsNullOrWhiteSpace(text)) return fallback;
        var trimmed = new string(text.Trim().TakeWhile(c => char.IsDigit(c) || c is '.' or '-' or '+').ToArray());
        return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) ? result : fallback;
    }
}




