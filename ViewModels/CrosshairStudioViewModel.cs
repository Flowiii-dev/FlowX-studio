using System.Windows;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using flowX.Models;
using flowX.Services;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Text.Json;
using System.Windows.Threading;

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
    private HotkeyChoice _scopeHoldHotkey = HotkeyChoiceFactory.Create(Key.None, ModifierKeys.None);
    private bool _scopeRightMouseEnabled = true;
    private string _imageStatus = "No image loaded";
    private bool _scopeMode;
    private bool _advancedMode;
    private readonly DispatcherTimer _scopeSaveTimer;
    private static string ScopeSettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "scope-settings.json");

    public CrosshairStudioViewModel(OverlayService overlay)
    {
        _overlay = overlay;
        _scopeMonitor = LoadScopeMonitor();
        LoadScopeSettings();
        _scopeSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _scopeSaveTimer.Tick += (_, _) => { _scopeSaveTimer.Stop(); SaveScopeSettings(); };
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
    public double PreviewScale { get => _previewScale; set => SaveScopeValue(ref _previewScale, Math.Clamp(value, 0.5, 2.5)); }
    public double ScopeLensDiameter { get => _scopeLensDiameter; set => SaveScopeValue(ref _scopeLensDiameter, Math.Clamp(value, 80, 320)); }
    public double ScopeMagnification { get => _scopeMagnification; set => SaveScopeValue(ref _scopeMagnification, Math.Clamp(value, 1, 8)); }
    public double ScopeDimAmount { get => _scopeDimAmount; set => SaveScopeValue(ref _scopeDimAmount, Math.Clamp(value, 0, 0.95)); }
    public string ScopeLensColor { get => _scopeLensColor; set => SaveScopeValue(ref _scopeLensColor, NormalizeColor(value, "#FFFFA36B")); }
    public string ScopeDimColor { get => _scopeDimColor; set => SaveScopeValue(ref _scopeDimColor, NormalizeColor(value, "#FF03080E")); }
    public HotkeyChoice ScopeHoldHotkey
    {
        get => _scopeHoldHotkey;
        set
        {
            if (value is null || value == _scopeHoldHotkey) return;
            if (Set(ref _scopeHoldHotkey, value)) SaveScopeSettingsSoon();
        }
    }
    public bool ScopeRightMouseEnabled { get => _scopeRightMouseEnabled; set => SaveScopeValue(ref _scopeRightMouseEnabled, value); }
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
    private void SaveScopeValue<T>(ref T field, T value)
    {
        if (!Set(ref field, value)) return;
        SaveScopeSettingsSoon();
    }
    private void SaveScopeSettingsSoon()
    {
        _scopeSaveTimer.Stop();
        _scopeSaveTimer.Start();
    }
    private void LoadScopeSettings()
    {
        try
        {
            var saved = JsonSerializer.Deserialize<SavedScopeSettings>(File.ReadAllText(ScopeSettingsPath));
            if (saved is null) return;
            _scopeLensDiameter = Math.Clamp(saved.LensDiameter, 80, 320);
            _scopeMagnification = Math.Clamp(saved.Magnification, 1, 8);
            _scopeDimAmount = Math.Clamp(saved.DimAmount, 0, 0.95);
            _scopeLensColor = NormalizeColor(saved.LensColor, "#FFFFA36B");
            _scopeDimColor = NormalizeColor(saved.DimColor, "#FF03080E");
            _previewScale = Math.Clamp(saved.PreviewScale, 0.5, 2.5);
            _scopeRightMouseEnabled = saved.RightMouseEnabled;
            if (Enum.IsDefined(saved.HoldKey))
                _scopeHoldHotkey = HotkeyChoiceFactory.Create(saved.HoldKey, saved.HoldModifiers);
        }
        catch { }
    }
    private void SaveScopeSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ScopeSettingsPath)!);
            File.WriteAllText(ScopeSettingsPath, JsonSerializer.Serialize(new SavedScopeSettings
            {
                LensDiameter = ScopeLensDiameter,
                Magnification = ScopeMagnification,
                DimAmount = ScopeDimAmount,
                LensColor = ScopeLensColor,
                DimColor = ScopeDimColor,
                PreviewScale = PreviewScale,
                RightMouseEnabled = ScopeRightMouseEnabled,
                HoldKey = ScopeHoldHotkey.Key,
                HoldModifiers = ScopeHoldHotkey.Modifiers
            }));
        }
        catch { }
    }
    public void SaveScopeSettingsNow()
    {
        _scopeSaveTimer.Stop();
        SaveScopeSettings();
    }
    private sealed class SavedScopeSettings
    {
        public double LensDiameter { get; set; } = 136;
        public double Magnification { get; set; } = 2.5;
        public double DimAmount { get; set; } = 0.7;
        public string LensColor { get; set; } = "#FFFFA36B";
        public string DimColor { get; set; } = "#FF03080E";
        public double PreviewScale { get; set; } = 1;
        public bool RightMouseEnabled { get; set; } = true;
        public Key HoldKey { get; set; } = Key.None;
        public ModifierKeys HoldModifiers { get; set; } = ModifierKeys.None;
    }
    private static string LoadScopeMonitor() { try { var value = File.ReadAllText(ScopeMonitorPath).Trim(); return value == "Default monitor" || value.StartsWith("Monitor ", StringComparison.Ordinal) ? value : "Default monitor"; } catch { return "Default monitor"; } }
    private static void SaveScopeMonitor(string value) { try { Directory.CreateDirectory(Path.GetDirectoryName(ScopeMonitorPath)!); File.WriteAllText(ScopeMonitorPath, value); } catch { } }
}





