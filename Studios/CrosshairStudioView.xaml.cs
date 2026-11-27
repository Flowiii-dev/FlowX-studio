using System.Windows.Controls;

using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using flowX.ViewModels;

namespace flowX.Studios;

public partial class CrosshairStudioView : UserControl
{
    private CrosshairStudioViewModel? _viewModel;
    private Point _lastPointer;
    private bool _hasPointer;
    private bool _draggingReticle;

    public CrosshairStudioView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (_viewModel is not null) _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _viewModel = e.NewValue as CrosshairStudioViewModel;
        if (_viewModel is not null) _viewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdateFocus(_hasPointer ? _lastPointer : new Point(PreviewViewport.ActualWidth / 2, PreviewViewport.ActualHeight / 2));
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CrosshairStudioViewModel.ScopeLensDiameter)
            or nameof(CrosshairStudioViewModel.ScopeMagnification)
            or nameof(CrosshairStudioViewModel.ScopeMode))
        {
            UpdateFocus(_hasPointer ? _lastPointer : new Point(PreviewViewport.ActualWidth / 2, PreviewViewport.ActualHeight / 2));
        }
    }

    private void PreviewViewport_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateFocus(_hasPointer ? _lastPointer : new Point(PreviewViewport.ActualWidth / 2, PreviewViewport.ActualHeight / 2));
    }

    private void PreviewViewport_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (_draggingReticle) { MoveReticle(e.GetPosition(PreviewViewport)); return; }
        if (_viewModel?.ScopeMode != true) return;
        _lastPointer = e.GetPosition(PreviewViewport);
        _hasPointer = true;
        UpdateFocus(_lastPointer);
    }

    private void PreviewViewport_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_viewModel?.AdvancedMode != true || _viewModel.ScopeMode || PreviewViewport.ActualWidth <= 0 || PreviewViewport.ActualHeight <= 0) return;
        _draggingReticle = true;
        PreviewViewport.CaptureMouse();
        MoveReticle(e.GetPosition(PreviewViewport));
        e.Handled = true;
    }

    private void PreviewViewport_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (!_draggingReticle) return;
        _draggingReticle = false;
        PreviewViewport.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void MoveReticle(Point point)
    {
        if (_viewModel is null) return;
        var scale = Math.Max(0.1, _viewModel.PreviewScale);
        _viewModel.Config.OffsetX = (point.X - PreviewViewport.ActualWidth / 2) / scale;
        _viewModel.Config.OffsetY = (point.Y - PreviewViewport.ActualHeight / 2) / scale;
    }

    private void UpdateFocus(Point requestedCenter)
    {
        if (_viewModel is null || PreviewViewport.ActualWidth <= 0 || PreviewViewport.ActualHeight <= 0) return;

        var width = PreviewViewport.ActualWidth;
        var height = PreviewViewport.ActualHeight;
        var diameter = Math.Min(_viewModel.ScopeLensDiameter, Math.Min(width, height) - 12);
        if (diameter <= 0) return;
        var radius = diameter / 2;
        var centerX = Math.Clamp(requestedCenter.X, radius + 2, width - radius - 2);
        var centerY = Math.Clamp(requestedCenter.Y, radius + 2, height - radius - 2);
        var center = new Point(centerX, centerY);

        Canvas.SetLeft(FocusLens, centerX - radius);
        Canvas.SetTop(FocusLens, centerY - radius);
        Canvas.SetLeft(LensInnerRing, centerX - radius);
        Canvas.SetTop(LensInnerRing, centerY - radius);

        var sourceDiameter = diameter / Math.Max(1, _viewModel.ScopeMagnification);
        var sourceX = Math.Clamp(centerX - sourceDiameter / 2, 0, Math.Max(0, width - sourceDiameter));
        var sourceY = Math.Clamp(centerY - sourceDiameter / 2, 0, Math.Max(0, height - sourceDiameter));
        if (FocusLens.Background is VisualBrush magnifierBrush)
            magnifierBrush.Viewbox = new Rect(sourceX, sourceY, sourceDiameter, sourceDiameter);

        var mask = new GeometryGroup { FillRule = FillRule.EvenOdd };
        mask.Children.Add(new RectangleGeometry(new Rect(0, 0, width, height)));
        mask.Children.Add(new EllipseGeometry(center, radius + 4, radius + 4));
        DimMask.Data = mask;
    }
}
