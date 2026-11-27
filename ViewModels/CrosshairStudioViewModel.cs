using System.Windows;
using System.Collections.ObjectModel;
using System.Windows.Media;
using flowX.Models;
using flowX.Services;
using System.Windows.Forms;
using System.Linq;
using System.IO;

namespace flowX.ViewModels;

public sealed class CrosshairStudioViewModel : ViewModelBase
{
    private readonly OverlayService _overlay;
    private string _selectedBackground = "Dark Cave";
    private double _previewScale = 1;
    private double _scopeLensDiameter = 136;
    private double _scopeMagnification = 2.5;
    private double _scopeDimAmount = 0.7;
    private string _scopeLensColor = "#FFFFA36B";
    private string _scopeDimColor = "#FF03080E";
    private string _scopeMonitor = "Default monitor";
    private string _imageStatus = "No image loaded";
    private bool _scopeMode;
    private bool _advancedMode;

    public CrosshairStudioViewModel(OverlayService overlay)
    {
        _overlay = overlay;
        _scopeMonitor = LoadScopeMonitor();
        Config = new CrosshairConfig();
        BackgroundChoices = new ObservableCollection<string> { "Dark Cave", "Bright Sky", "Neon Cyber", "Checkerboard" };
        _overlay.StateChanged += (_, _) => RefreshOverlayState();
        ResetZoomCommand = new RelayCommand(_ => PreviewScale = 1);
        ToggleOverlayCommand = new RelayCommand(_ => _overlay.Toggle());
        AddScopeCommand = new RelayCommand(_ => Config.ScopeEnabled = true);
    }

    public CrosshairConfig Config { get; }
    public bool ScopeMode { get => _scopeMode; set { if (Set(ref _scopeMode, value)) { OnPropertyChanged(nameof(InspectorTitle)); OnPropertyChanged(nameof(InspectorSubtitle)); OnPropertyChanged(nameof(InspectorHelperText)); OnPropertyChanged(nameof(PreviewHeading)); OnPropertyChanged(nameof(PreviewSubtitle)); OnPropertyChanged(nameof(PreviewFooterText)); } } }
    public bool AdvancedMode { get => _advancedMode; set => Set(ref _advancedMode, value); }
    public string InspectorTitle => ScopeMode ? "FOCUS RING" : "CROSSHAIR INSPECTOR";
    public string InspectorSubtitle => ScopeMode ? "Spyglass preview" : "Fine tune your setup";
    public string InspectorHelperText => ScopeMode
        ? "The focus ring magnifies the scene under your pointer while the surrounding area dims. This preview stays inside flowX."
        : "Edit a live crosshair or export it as a native CS2 config. FlowX's separate screen overlay is not guaranteed to be allowed on VAC-secured servers.";
    public string PreviewHeading => ScopeMode ? "SPYGLASS PREVIEW" : "LIVE PREVIEW";
    public string PreviewSubtitle => ScopeMode ? "Move the pointer to reposition the magnified focus ring" : "See every adjustment in real time";
    public string PreviewFooterText => ScopeMode ? "MOVE POINTER TO INSPECT · LOCAL PREVIEW" : "FLOWX AIM TEST";
    public ObservableCollection<string> BackgroundChoices { get; }
    public string SelectedBackground
    {
        get => _selectedBackground;
        set
        {
            if (Set(ref _selectedBackground, value))
            {
                OnPropertyChanged(nameof(PreviewBackground));
                OnPropertyChanged(nameof(IsCheckerboard));
            }
        }
    }
    public Brush PreviewBackground => SelectedBackground switch
    {
        "Bright Sky" => new LinearGradientBrush(Color.FromRgb(87, 153, 199), Color.FromRgb(210, 236, 248), 60),
        "Neon Cyber" => new LinearGradientBrush(Color.FromRgb(12, 13, 39), Color.FromRgb(85, 22, 112), 45),
        "Checkerboard" => CreateCheckerboard(),
        _ => new LinearGradientBrush(Color.FromRgb(29, 45, 57), Color.FromRgb(7, 13, 19), 55)
    };
    public bool IsCheckerboard => SelectedBackground == "Checkerboard";
    public double PreviewScale { get => _previewScale; set => Set(ref _previewScale, Math.Clamp(value, 0.5, 2.5)); }
    public double ScopeLensDiameter { get => _scopeLensDiameter; set => Set(ref _scopeLensDiameter, Math.Clamp(value, 80, 320)); }
    public double ScopeMagnification { get => _scopeMagnification; set => Set(ref _scopeMagnification, Math.Clamp(value, 1, 8)); }
    public double ScopeDimAmount { get => _scopeDimAmount; set => Set(ref _scopeDimAmount, Math.Clamp(value, 0, 0.95)); }
    public string ScopeLensColor { get => _scopeLensColor; set => Set(ref _scopeLensColor, NormalizeColor(value, "#FFFFA36B")); }
    public string ScopeDimColor { get => _scopeDimColor; set => Set(ref _scopeDimColor, NormalizeColor(value, "#FF03080E")); }
    public string ScopeMonitor { get => _scopeMonitor; set { if (Set(ref _scopeMonitor, value)) { OnPropertyChanged(nameof(ScopeMonitorIndex)); SaveScopeMonitor(value); } } }
    public int ScopeMonitorIndex => ScopeMonitor == "Default monitor" ? -1 :
        int.TryParse(ScopeMonitor.AsSpan("Monitor ".Length), out var index) ? index - 1 : -1;
    public string[] ScopeMonitorChoices => ["Default monitor", .. Enumerable.Range(1, Math.Max(1, Screen.AllScreens.Length)).Select(i => $"Monitor {i}")];
    public bool OverlayEnabled => _overlay.IsEnabled;
    public string OverlayLabel => OverlayEnabled ? "OVERLAY LIVE" : "OVERLAY OFF";
    public string ImageStatus { get => _imageStatus; set => Set(ref _imageStatus, value); }
    public RelayCommand ResetZoomCommand { get; }
    public RelayCommand ToggleOverlayCommand { get; }
    public RelayCommand AddScopeCommand { get; }
    public void RefreshOverlayState() { OnPropertyChanged(nameof(OverlayEnabled)); OnPropertyChanged(nameof(OverlayLabel)); }

    private static Brush CreateCheckerboard()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(38, 48, 61)), null, new RectangleGeometry(new Rect(0, 0, 32, 32))));
        var squares = new GeometryGroup();
        squares.Children.Add(new RectangleGeometry(new Rect(0, 0, 16, 16)));
        squares.Children.Add(new RectangleGeometry(new Rect(16, 16, 16, 16)));
        group.Children.Add(new GeometryDrawing(new SolidColorBrush(Color.FromRgb(26, 35, 47)), null, squares));
        var brush = new DrawingBrush(group) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 32, 32), ViewportUnits = BrushMappingMode.Absolute, Stretch = Stretch.None };
        brush.Freeze();
        return brush;
    }

    private static string NormalizeColor(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        try { return ((Color)ColorConverter.ConvertFromString(value)).ToString(); }
        catch { return fallback; }
    }

    private static string ScopeMonitorPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "scope-monitor.txt");
    private static string LoadScopeMonitor() { try { var value = File.ReadAllText(ScopeMonitorPath).Trim(); return value == "Default monitor" || value.StartsWith("Monitor ", StringComparison.Ordinal) ? value : "Default monitor"; } catch { return "Default monitor"; } }
    private static void SaveScopeMonitor(string value) { try { Directory.CreateDirectory(Path.GetDirectoryName(ScopeMonitorPath)!); File.WriteAllText(ScopeMonitorPath, value); } catch { } }
}





