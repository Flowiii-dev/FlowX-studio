using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace flowX.Controls;

public partial class ColorPickerControl : UserControl
{
    private bool _syncing;
    private bool _draggingHue;
    private bool _draggingPlane;
    private double _hue;
    private double _saturation = 1;
    private double _value = 1;
    private readonly DispatcherTimer _hsvUpdateTimer;
    public static readonly DependencyProperty SelectedColorProperty = DependencyProperty.Register(
        nameof(SelectedColor), typeof(string), typeof(ColorPickerControl), new FrameworkPropertyMetadata("#FFFFFFFF", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedColorChanged));

    public ColorPickerControl()
    {
        InitializeComponent();
        _hsvUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _hsvUpdateTimer.Tick += (_, _) => { _hsvUpdateTimer.Stop(); ApplyHsv(); };
        Palette = new ObservableCollection<string> { "#FFFFFFFF", "#FFFF7A1A", "#FF55C7F4", "#FF47D6A4", "#FFFFD166", "#FFFF6384", "#FF9A6BFF", "#FF111827" };
        Swatches.ItemsSource = Palette;
        Loaded += (_, _) => SyncFromColor();
    }

    public string SelectedColor { get => (string)GetValue(SelectedColorProperty); set => SetValue(SelectedColorProperty, value); }
    public ObservableCollection<string> Palette { get; }

    private static void OnSelectedColorChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) => ((ColorPickerControl)d).SyncFromColor();

    private void SyncFromColor()
    {
        if (!IsLoaded || !TryParse(SelectedColor, out var color)) return;
        _syncing = true;
        HexBox.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        RedSlider.Value = color.R; GreenSlider.Value = color.G; BlueSlider.Value = color.B;
        RedValue.Text = color.R.ToString(CultureInfo.InvariantCulture);
        GreenValue.Text = color.G.ToString(CultureInfo.InvariantCulture);
        BlueValue.Text = color.B.ToString(CultureInfo.InvariantCulture);
        RgbToHsv(color, out _hue, out _saturation, out _value);
        UpdatePickerVisuals();
        _syncing = false;
    }

    private void HexBox_LostFocus(object sender, RoutedEventArgs e) => CommitHex();
    private void HexBox_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { CommitHex(); e.Handled = true; } }
    private void CommitHex()
    {
        if (TryParse(HexBox.Text, out var color)) SelectedColor = $"#FF{color.R:X2}{color.G:X2}{color.B:X2}";
        else SyncFromColor();
    }
    private void Swatch_Click(object sender, RoutedEventArgs e) { if (sender is Button { Tag: string color }) SelectedColor = color; }

    private void HueBar_MouseDown(object sender, MouseButtonEventArgs e) { _draggingHue = true; HueBar.CaptureMouse(); SetHue(e.GetPosition(HueBar).X); e.Handled = true; }
    private void HueBar_MouseMove(object sender, MouseEventArgs e) { if (_draggingHue && e.LeftButton == MouseButtonState.Pressed) SetHue(e.GetPosition(HueBar).X); }
    private void HueBar_MouseUp(object sender, MouseButtonEventArgs e) { if (_draggingHue) { SetHue(e.GetPosition(HueBar).X); _draggingHue = false; HueBar.ReleaseMouseCapture(); } }
    private void Plane_MouseDown(object sender, MouseButtonEventArgs e) { _draggingPlane = true; ColorPlane.CaptureMouse(); SetPlane(e.GetPosition(ColorPlane)); e.Handled = true; }
    private void Plane_MouseMove(object sender, MouseEventArgs e) { if (_draggingPlane && e.LeftButton == MouseButtonState.Pressed) SetPlane(e.GetPosition(ColorPlane)); }
    private void Plane_MouseUp(object sender, MouseButtonEventArgs e) { if (_draggingPlane) { SetPlane(e.GetPosition(ColorPlane)); _draggingPlane = false; ColorPlane.ReleaseMouseCapture(); } }
    private void SetHue(double x) { _hue = Math.Clamp(x / Math.Max(1, HueBar.ActualWidth), 0, 1) * 360; UpdatePickerVisuals(); QueueHsvUpdate(); }
    private void SetPlane(Point p) { _saturation = Math.Clamp(p.X / Math.Max(1, ColorPlane.ActualWidth), 0, 1); _value = 1 - Math.Clamp(p.Y / Math.Max(1, ColorPlane.ActualHeight), 0, 1); UpdatePickerVisuals(); QueueHsvUpdate(); }
    private void QueueHsvUpdate() { _hsvUpdateTimer.Stop(); _hsvUpdateTimer.Start(); }
    private void ApplyHsv() { var c = HsvToRgb(_hue, _saturation, _value); SelectedColor = $"#FF{c.R:X2}{c.G:X2}{c.B:X2}"; }
    private void UpdatePickerVisuals()
    {
        if (!IsLoaded || HueBar.ActualWidth <= 0 || ColorPlane.ActualWidth <= 0) return;
        var hueColor = HsvToRgb(_hue, 1, 1);
        ColorPlane.Background = new SolidColorBrush(hueColor);
        SaturationLayer.Width = ColorPlane.ActualWidth; SaturationLayer.Height = ColorPlane.ActualHeight;
        SaturationLayer.Fill = new LinearGradientBrush(Colors.White, Color.FromArgb(0, 255, 255, 255), 0);
        ValueLayer.Width = ColorPlane.ActualWidth; ValueLayer.Height = ColorPlane.ActualHeight;
        ValueLayer.Fill = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Colors.Black, 90);
        Canvas.SetLeft(HueThumb, Math.Clamp(_hue / 360 * HueBar.ActualWidth - HueThumb.Width / 2, 0, HueBar.ActualWidth - HueThumb.Width));
        Canvas.SetTop(HueThumb, (HueBar.ActualHeight - HueThumb.Height) / 2);
        Canvas.SetLeft(PlaneThumb, Math.Clamp(_saturation * ColorPlane.ActualWidth - PlaneThumb.Width / 2, 0, ColorPlane.ActualWidth - PlaneThumb.Width));
        Canvas.SetTop(PlaneThumb, Math.Clamp((1 - _value) * ColorPlane.ActualHeight - PlaneThumb.Height / 2, 0, ColorPlane.ActualHeight - PlaneThumb.Height));
    }

    private static void RgbToHsv(Color c, out double h, out double s, out double v)
    {
        var r=c.R/255d; var g=c.G/255d; var b=c.B/255d; var max=Math.Max(r,Math.Max(g,b)); var min=Math.Min(r,Math.Min(g,b)); var delta=max-min; v=max; s=max==0?0:delta/max;
        if(delta==0) h=0; else if(max==r) h=60*((g-b)/delta%6); else if(max==g) h=60*((b-r)/delta+2); else h=60*((r-g)/delta+4);
        if(h<0)h+=360;
    }
    private static Color HsvToRgb(double hue, double saturation, double value)
    {
        var chroma=value*saturation; var x=chroma*(1-Math.Abs(hue/60%2-1)); var m=value-chroma;
        var (r,g,b)=hue switch { <60=>(chroma,x,0d), <120=>(x,chroma,0d), <180=>(0d,chroma,x), <240=>(0d,x,chroma), <300=>(x,0d,chroma), _=>(chroma,0d,x) };
        return Color.FromRgb((byte)Math.Round((r+m)*255),(byte)Math.Round((g+m)*255),(byte)Math.Round((b+m)*255));
    }
    private void Rgb_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || !IsLoaded) return;
        var r = (byte)Math.Round(RedSlider.Value); var g = (byte)Math.Round(GreenSlider.Value); var b = (byte)Math.Round(BlueSlider.Value);
        _syncing = true;
        RedValue.Text = r.ToString(CultureInfo.InvariantCulture); GreenValue.Text = g.ToString(CultureInfo.InvariantCulture); BlueValue.Text = b.ToString(CultureInfo.InvariantCulture);
        _syncing = false;
        SelectedColor = $"#FF{r:X2}{g:X2}{b:X2}";
    }
    private static bool TryParse(string? value, out Color color)
    {
        try { color = (Color)ColorConverter.ConvertFromString(value ?? "")!; return true; }
        catch { color = Colors.White; return false; }
    }
}

