using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shapes;
using System.Windows.Threading;
using System.Windows.Forms;
using System.Linq;
using flowX.ViewModels;

namespace flowX.Services;

/// <summary>A click-through, live desktop magnifier with an adjustable circular viewport.</summary>
internal sealed class ScopeOverlayWindow : Window
{
    private readonly CrosshairStudioViewModel _settings;
    private readonly DispatcherTimer _timer;
    private readonly Canvas _canvas = new() { IsHitTestVisible = false };
    private readonly ScaleTransform _lensScale = new(1, 1);
    private bool _pinned;
    private bool _hiding;
    public bool RightButtonEnabled { get => _settings.ScopeRightMouseEnabled; set => _settings.ScopeRightMouseEnabled = value; }
    public event Action? BecameVisible;
    private readonly Image _lensImage = new() { Stretch = Stretch.Fill, SnapsToDevicePixels = true };
    private readonly Ellipse _lensBorder = new() { Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly System.Windows.Shapes.Path _dimMask = new() { IsHitTestVisible = false };
    private const int WsExTransparent = 0x00000020, WsExToolWindow = 0x00000080, WsExLayered = 0x00080000, WsExNoActivate = 0x08000000;
    private const uint WdaExcludeFromCapture = 0x00000011;

    public ScopeOverlayWindow(CrosshairStudioViewModel settings)
    {
        _settings = settings;
        RenderOptions.SetBitmapScalingMode(_lensImage, BitmapScalingMode.HighQuality);
        WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
        Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false;
        Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        _canvas.Children.Add(_dimMask);
        _lensImage.Clip = new EllipseGeometry();
        _canvas.Children.Add(_lensImage); _canvas.Children.Add(_lensBorder); Content = _canvas;
        _lensImage.RenderTransformOrigin = new Point(0.5, 0.5);
        _lensImage.RenderTransform = _lensScale;
        SourceInitialized += (_, _) => MakeClickThrough();
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => RefreshFrame();
        _timer.Start();
    }

    private void RefreshFrame()
    {
        var rightHeld = RightButtonEnabled && (GetAsyncKeyState(0x02) & 0x8000) != 0;
        var hold = _settings.ScopeHoldHotkey;
        var keyHeld = hold.Key != Key.None &&
            (GetAsyncKeyState(KeyInterop.VirtualKeyFromKey(hold.Key)) & 0x8000) != 0 &&
            ModifiersHeld(hold.Modifiers);
        UpdateVisibility(rightHeld || keyHeld);
        if (!IsVisible || ActualWidth <= 0 || ActualHeight <= 0) return;

        var diameter = Math.Clamp(_settings.ScopeLensDiameter, 80, 320);
        var zoom = Math.Clamp(_settings.ScopeMagnification, 1, 8);
        var radius = diameter / 2;
        var screens = Screen.AllScreens;
        var target = _settings.ScopeMonitorIndex >= 0 && _settings.ScopeMonitorIndex < screens.Length
            ? screens[_settings.ScopeMonitorIndex]
            : screens.FirstOrDefault(s => s.Primary) ?? screens[0];
        var bounds = target.Bounds;
        var virtualLeft = GetSystemMetrics(76);
        var virtualTop = GetSystemMetrics(77);
        var virtualWidth = Math.Max(1, GetSystemMetrics(78));
        var virtualHeight = Math.Max(1, GetSystemMetrics(79));
        var centerX = (bounds.Left + bounds.Width / 2d - virtualLeft) / virtualWidth * ActualWidth;
        var centerY = (bounds.Top + bounds.Height / 2d - virtualTop) / virtualHeight * ActualHeight;
        var captureWidth = Math.Max(1, (int)Math.Round(diameter / zoom));
        var captureLeft = bounds.Left + bounds.Width / 2 - captureWidth / 2;
        var captureTop = bounds.Top + bounds.Height / 2 - captureWidth / 2;
        var bitmap = Capture(captureLeft, captureTop, captureWidth);
        if (bitmap is not null) _lensImage.Source = bitmap;

        _lensImage.Width = _lensBorder.Width = diameter; _lensImage.Height = _lensBorder.Height = diameter;
        _lensBorder.Stroke = ToBrush(_settings.ScopeLensColor, Colors.Orange);
        Canvas.SetLeft(_lensImage, centerX - radius); Canvas.SetTop(_lensImage, centerY - radius);
        Canvas.SetLeft(_lensBorder, centerX - radius); Canvas.SetTop(_lensBorder, centerY - radius);
        _lensImage.Clip = new EllipseGeometry(new Rect(0, 0, diameter, diameter));
        var group = new GeometryGroup { FillRule = FillRule.EvenOdd };
        group.Children.Add(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
        var openingRadius = radius * _lensScale.ScaleX;
        group.Children.Add(new EllipseGeometry(new Point(centerX, centerY), openingRadius + 2, openingRadius + 2));
        _dimMask.Data = group;
        _dimMask.Fill = ToBrush(_settings.ScopeDimColor, Color.FromRgb(3, 8, 14));
        _dimMask.Opacity = Math.Clamp(_settings.ScopeDimAmount, 0, 0.95);
        _dimMask.Width = ActualWidth; _dimMask.Height = ActualHeight;
    }

    private static Brush ToBrush(string value, Color fallback)
    {
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(value);
            var brush = new SolidColorBrush(color); brush.Freeze(); return brush;
        }
        catch { return new SolidColorBrush(fallback); }
    }

    private static bool ModifiersHeld(ModifierKeys modifiers) =>
        (!modifiers.HasFlag(ModifierKeys.Control) || IsEitherKeyDown(0xA2, 0xA3)) &&
        (!modifiers.HasFlag(ModifierKeys.Shift) || IsEitherKeyDown(0xA0, 0xA1)) &&
        (!modifiers.HasFlag(ModifierKeys.Alt) || IsEitherKeyDown(0xA4, 0xA5)) &&
        (!modifiers.HasFlag(ModifierKeys.Windows) || IsEitherKeyDown(0x5B, 0x5C));

    private static bool IsEitherKeyDown(int leftKey, int rightKey) =>
        (GetAsyncKeyState(leftKey) & 0x8000) != 0 || (GetAsyncKeyState(rightKey) & 0x8000) != 0;

    private void UpdateVisibility(bool rightHeld = false)
    {
        if (_pinned || rightHeld)
        {
            if (IsVisible || _hiding) return;
            Show();
            BecameVisible?.Invoke();
            _lensImage.Opacity = 0;
            _lensScale.ScaleX = _lensScale.ScaleY = 0.01;
            _dimMask.Opacity = 0;
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(220);
            _lensImage.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, duration) { EasingFunction = ease });
            _lensScale.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(0.01, 1, duration) { EasingFunction = ease });
            _lensScale.BeginAnimation(ScaleTransform.ScaleYProperty, new System.Windows.Media.Animation.DoubleAnimation(0.01, 1, duration) { EasingFunction = ease });
            _dimMask.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, _settings.ScopeDimAmount, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
        }
        else if (IsVisible && !_hiding)
        {
            _hiding = true;
            var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseIn };
            var fade = new System.Windows.Media.Animation.DoubleAnimation(_lensImage.Opacity, 0, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease };
            fade.Completed += (_, _) => { Hide(); _hiding = false; };
            _lensImage.BeginAnimation(OpacityProperty, fade);
            _lensScale.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.01, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            _lensScale.BeginAnimation(ScaleTransform.ScaleYProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.01, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
            _dimMask.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(_dimMask.Opacity, 0, TimeSpan.FromMilliseconds(130)) { EasingFunction = ease });
        }
    }

    public bool TogglePinned() { _pinned = !_pinned; UpdateVisibility(); return _pinned; }
    public bool IsPinned => _pinned;

    private void MakeClickThrough()
    {
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(handle, -20).ToInt64();
        SetWindowLongPtr(handle, -20, new IntPtr(style | WsExLayered | WsExTransparent | WsExToolWindow | WsExNoActivate));
        SetWindowDisplayAffinity(handle, WdaExcludeFromCapture);
    }

    private static BitmapSource? Capture(int x, int y, int size)
    {
        IntPtr screen = IntPtr.Zero, memory = IntPtr.Zero, bitmap = IntPtr.Zero, previous = IntPtr.Zero;
        try
        {
            screen = GetDC(IntPtr.Zero);
            memory = CreateCompatibleDC(screen);
            bitmap = CreateCompatibleBitmap(screen, size, size);
            previous = SelectObject(memory, bitmap);
            if (!BitBlt(memory, 0, 0, size, size, screen, x, y, 0x00CC0020)) return null;
            var result = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(size, size));
            result.Freeze(); return result;
        }
        catch { return null; }
        finally
        {
            if (previous != IntPtr.Zero) SelectObject(memory, previous);
            if (bitmap != IntPtr.Zero) DeleteObject(bitmap);
            if (memory != IntPtr.Zero) DeleteDC(memory);
            if (screen != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool BitBlt(IntPtr destination, int x, int y, int width, int height, IntPtr source, int sourceX, int sourceY, uint operation);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)] private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);
    private static IntPtr GetWindowLongPtr(IntPtr hWnd, int index) => IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, index) : new IntPtr(GetWindowLong32(hWnd, index));
    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value) => IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, index, value) : new IntPtr(SetWindowLong32(hWnd, index, value.ToInt32()));
}
