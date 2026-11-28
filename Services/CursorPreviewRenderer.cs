using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace flowX.Services;

internal static class CursorPreviewRenderer
{
    private const int PreviewSize = 72;
    private const int CursorSize = 52;
    private const uint DrawIconNormal = 0x0003;

    public static BitmapSource? Render(string path)
    {
        if (!File.Exists(path)) return null;
        var cursor = LoadCursorFromFile(path);
        if (cursor == IntPtr.Zero) return null;

        var screen = IntPtr.Zero;
        var memory = IntPtr.Zero;
        var bitmap = IntPtr.Zero;
        var previous = IntPtr.Zero;
        try
        {
            screen = GetDC(IntPtr.Zero);
            if (screen == IntPtr.Zero) return null;
            memory = CreateCompatibleDC(screen);
            if (memory == IntPtr.Zero) return null;
            bitmap = CreateCompatibleBitmap(screen, PreviewSize, PreviewSize);
            if (bitmap == IntPtr.Zero) return null;
            previous = SelectObject(memory, bitmap);
            if (previous == IntPtr.Zero || previous == new IntPtr(-1)) return null;

            using var brush = new SafeBrush(CreateSolidBrush(GetPreviewBackgroundColor()));
            var area = new RectNative { Left = 0, Top = 0, Right = PreviewSize, Bottom = PreviewSize };
            if (brush.Handle == IntPtr.Zero || FillRect(memory, ref area, brush.Handle) == 0) return null;
            var offset = (PreviewSize - CursorSize) / 2;
            if (!DrawIconEx(memory, offset, offset, cursor, CursorSize, CursorSize, 0, IntPtr.Zero, DrawIconNormal)) return null;

            var source = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty,
                BitmapSizeOptions.FromWidthAndHeight(PreviewSize, PreviewSize));
            source.Freeze();
            return source;
        }
        catch { return null; }
        finally
        {
            DestroyCursor(cursor);
            if (previous != IntPtr.Zero && previous != new IntPtr(-1)) SelectObject(memory, previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (memory != IntPtr.Zero) DeleteDC(memory);
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
        }
    }

    private static uint GetPreviewBackgroundColor()
    {
        if (Application.Current?.TryFindResource("PanelBrush") is SolidColorBrush brush)
        {
            var color = brush.Color;
            return (uint)(color.R | color.G << 8 | color.B << 16);
        }
        return 0x002B221C;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadCursorFromFile(string fileName);
    [DllImport("user32.dll")] private static extern bool DestroyCursor(IntPtr cursor);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint color);
    [DllImport("user32.dll")] private static extern int FillRect(IntPtr dc, ref RectNative rect, IntPtr brush);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int width, int height, uint step,
        IntPtr flickerFreeBrush, uint flags);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative { public int Left, Top, Right, Bottom; }

    private sealed class SafeBrush(IntPtr handle) : IDisposable
    {
        public IntPtr Handle { get; } = handle;
        public void Dispose() { if (Handle != IntPtr.Zero) DeleteObject(Handle); }
    }
}
