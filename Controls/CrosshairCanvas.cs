using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using flowX.Models;
using flowX.Services;

namespace flowX.Controls;

public sealed class CrosshairCanvas : FrameworkElement
{
    private BitmapSource? _image;
    private string? _loadedPath;
    private CrosshairConfig? _config;

    public static readonly DependencyProperty ConfigProperty = DependencyProperty.Register(
        nameof(Config), typeof(CrosshairConfig), typeof(CrosshairCanvas), new FrameworkPropertyMetadata(null, OnConfigChanged));
    public static readonly DependencyProperty ScaleProperty = DependencyProperty.Register(
        nameof(Scale), typeof(double), typeof(CrosshairCanvas), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public CrosshairConfig? Config
    {
        get => (CrosshairConfig?)GetValue(ConfigProperty);
        set => SetValue(ConfigProperty, value);
    }
    public double Scale { get => (double)GetValue(ScaleProperty); set => SetValue(ScaleProperty, value); }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (Config is not null) CrosshairRenderer.Draw(drawingContext, new Rect(0, 0, ActualWidth, ActualHeight), Config, Scale, _image);
    }

    private static void OnConfigChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var canvas = (CrosshairCanvas)d;
        if (canvas._config is not null) canvas._config.PropertyChanged -= canvas.OnModelChanged;
        canvas._config = e.NewValue as CrosshairConfig;
        if (canvas._config is not null) canvas._config.PropertyChanged += canvas.OnModelChanged;
        canvas.LoadImage();
        canvas.InvalidateVisual();
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CrosshairConfig.ImagePath) or nameof(CrosshairConfig.ImageMode)) LoadImage();
        InvalidateVisual();
    }

    private void LoadImage()
    {
        var path = Config?.ImagePath;
        if (string.Equals(path, _loadedPath, StringComparison.OrdinalIgnoreCase)) return;
        _loadedPath = path;
        _image = null;
        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try { _image = ImageImportService.Load(path); }
            catch { _image = null; }
        }
    }
}

