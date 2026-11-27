using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using flowX.Models;

namespace flowX.Services;

public static class CrosshairRenderer
{
    public static void Draw(DrawingContext dc, Rect bounds, CrosshairConfig config, double scale = 1, BitmapSource? image = null)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        var centerX = bounds.X + bounds.Width / 2 + config.OffsetX * scale;
        var centerY = bounds.Y + bounds.Height / 2 + config.OffsetY * scale;
        var opacity = config.Opacity;
        dc.PushTransform(new RotateTransform(config.Rotation, centerX, centerY));
        if (config.ImageMode && image is not null)
        {
            var maxSide = 96 * config.ImageScale * scale;
            var ratio = maxSide / Math.Max(image.PixelWidth, image.PixelHeight);
            var width = image.PixelWidth * ratio;
            var height = image.PixelHeight * ratio;
            var rect = new Rect(centerX - width / 2, centerY - height / 2, width, height);
            dc.PushOpacity(opacity);
            dc.DrawImage(image, rect);
            dc.Pop();
            dc.Pop();
            return;
        }

        if (config.ScopeEnabled)
        {
            var radius = config.ScopeRadius * scale;
            var pen = new Pen(BrushFrom(config.Color, opacity), Math.Max(1, config.Thickness * scale));
            dc.DrawEllipse(null, pen, new Point(centerX, centerY), radius, radius);
            for (var i = 0; i < config.ScopeTickCount; i++)
            {
                var angle = Math.PI * 2 * i / config.ScopeTickCount;
                var inner = radius - 8 * scale;
                dc.DrawLine(pen, new Point(centerX + Math.Cos(angle) * inner, centerY + Math.Sin(angle) * inner), new Point(centerX + Math.Cos(angle) * radius, centerY + Math.Sin(angle) * radius));
            }
        }
        var stroke = Math.Max(0.1, config.Thickness * scale);
        var gap = config.CenterGap * scale;
        var length = config.LineLength * scale;
        var outline = Math.Max(0, config.OutlineThickness * scale);
        var foreground = BrushFrom(config.Color, opacity);
        var outlineBrush = BrushFrom(config.OutlineColor, opacity);
        var rectangles = config.TStyle
            ? new[]
            {
                new Rect(centerX - stroke / 2, centerY + gap, stroke, length),
                new Rect(centerX - gap - length, centerY - stroke / 2, length, stroke),
                new Rect(centerX + gap, centerY - stroke / 2, length, stroke)
            }
            : new[]
            {
                new Rect(centerX - stroke / 2, centerY - gap - length, stroke, length),
                new Rect(centerX - stroke / 2, centerY + gap, stroke, length),
                new Rect(centerX - gap - length, centerY - stroke / 2, length, stroke),
                new Rect(centerX + gap, centerY - stroke / 2, length, stroke)
            };
        foreach (var rect in rectangles)
        {
            if (rect.Width <= 0 || rect.Height <= 0) continue;
            if (outline > 0)
            {
                var outer = new Rect(rect.X - outline, rect.Y - outline, rect.Width + outline * 2, rect.Height + outline * 2);
                dc.DrawRectangle(outlineBrush, null, outer);
            }
            dc.DrawRectangle(foreground, null, rect);
        }
        if (config.CenterDotEnabled)
        {
            var size = config.CenterDotSize * scale;
            if (outline > 0) dc.DrawEllipse(outlineBrush, null, new Point(centerX, centerY), size / 2 + outline, size / 2 + outline);
            dc.DrawEllipse(BrushFrom(config.CenterDotColor, opacity), null, new Point(centerX, centerY), size / 2, size / 2);
        }
        dc.Pop();
    }

    public static Brush BrushFrom(string value, double opacity)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(value)!;
            var brush = new SolidColorBrush(color) { Opacity = Math.Clamp(opacity, 0, 1) };
            brush.Freeze();
            return brush;
        }
        catch { return Brushes.White; }
    }
}





