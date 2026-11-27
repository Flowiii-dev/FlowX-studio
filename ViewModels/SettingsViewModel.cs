using System.Windows;
using System.Windows.Media;
using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
using flowX.Controls;

namespace flowX.ViewModels;

public sealed class SettingsViewModel : ViewModelBase
{
    public static event Action<string>? ThemeChanged;
    public static event Action<bool>? TrayEnabledChanged;
    private readonly UserSettings _settings = LoadSettings();
    private string _selectedScheme;
    private bool _trayEnabled;
    private bool _soundEffectsEnabled;
    private bool _startWithWindows;
    private string _customAccentColor;
    private string _customBackgroundStartColor;
    private string _customBackgroundEndColor;
    private static BitmapSource? _whiteLogoBase;
    private static readonly Dictionary<string, BitmapSource> TaskbarIcons = new(StringComparer.OrdinalIgnoreCase);
    public SettingsViewModel() { _selectedScheme = IsKnownScheme(_settings.Scheme) ? _settings.Scheme : "Ember"; _settings.Scheme = _selectedScheme; _trayEnabled = _settings.TrayEnabled; _soundEffectsEnabled = _settings.SoundEffectsEnabled; _startWithWindows = _settings.StartWithWindows || IsStartupConfigured(); _customAccentColor = _settings.CustomAccentColor; _customBackgroundStartColor = _settings.CustomBackgroundStartColor; _customBackgroundEndColor = _settings.CustomBackgroundEndColor; Apply(_selectedScheme); UpdateLogo(_selectedScheme); }
    public string[] Schemes { get; } = ["Ember", "Ocean", "Violet", "Emerald", "White", "Custom"];
    public string SelectedScheme
    {
        get => _selectedScheme;
        set { if (Set(ref _selectedScheme, value)) { Apply(value); UpdateLogo(value); _settings.Scheme = value; Save(); ThemeChanged?.Invoke(value); if (SoundEffectsEnabled) System.Media.SystemSounds.Asterisk.Play(); OnPropertyChanged(nameof(IsCustomScheme)); } }
    }
    public bool IsCustomScheme => SelectedScheme == "Custom";
    public string[] BackgroundModes { get; } = ["Dark", "White", "Black", "OLED", "Custom gradient"];
    public string BackgroundMode { get => _settings.BackgroundMode; set { if (_settings.BackgroundMode != value) { _settings.BackgroundMode = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsCustomBackground)); Apply(SelectedScheme); Save(); } } }
    public bool IsCustomBackground => BackgroundMode == "Custom gradient";
    public string CustomBackgroundStartColor { get => _customBackgroundStartColor; set { if (Set(ref _customBackgroundStartColor, value)) { _settings.CustomBackgroundStartColor = value; if (IsCustomBackground) Apply(SelectedScheme); Save(); } } }
    public string CustomBackgroundEndColor { get => _customBackgroundEndColor; set { if (Set(ref _customBackgroundEndColor, value)) { _settings.CustomBackgroundEndColor = value; if (IsCustomBackground) Apply(SelectedScheme); Save(); } } }
    public string CustomAccentColor { get => _customAccentColor; set { if (Set(ref _customAccentColor, value)) { _settings.CustomAccentColor = value; if (IsCustomScheme) { Apply(SelectedScheme); UpdateLogo(SelectedScheme); ThemeChanged?.Invoke(SelectedScheme); } Save(); } } }
    public bool TrayEnabled { get => _trayEnabled; set { if (Set(ref _trayEnabled, value)) { _settings.TrayEnabled = value; Save(); TrayEnabledChanged?.Invoke(value); if (SoundEffectsEnabled) System.Media.SystemSounds.Asterisk.Play(); } } }
    public bool SoundEffectsEnabled { get => _soundEffectsEnabled; set { if (Set(ref _soundEffectsEnabled, value)) { _settings.SoundEffectsEnabled = value; Save(); if (value) System.Media.SystemSounds.Asterisk.Play(); } } }
    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (!Set(ref _startWithWindows, value)) return;
            _settings.StartWithWindows = value;
            try
            {
                using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                if (value) run?.SetValue("FlowX", $"\"{Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "FlowX.exe")}\"");
                else run?.DeleteValue("FlowX", false);
            }
            catch { _startWithWindows = false; OnPropertyChanged(); }
            Save();
        }
    }
    private static bool IsStartupConfigured()
    {
        try { using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); return run?.GetValue("FlowX") is string value && value.Contains("FlowX.exe", StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    private void Apply(string scheme)
    {
        var (accent, soft, cyan) = scheme switch
        {
            "Ocean" => ("#FF28A9E0", "#FF73CCF5", "#FF8BDFFF"),
            "Violet" => ("#FF9A70F5", "#FFC2A8FF", "#FF8BDFFF"),
            "Emerald" => ("#FF36BD8A", "#FF7DE0B5", "#FF8BDFFF"),
            "White" => ("#FFE3EAF2", "#FFFFFFFF", "#FFC8D5E4"),
            "Custom" => (CustomAccentColor, Brighten(CustomAccentColor), Brighten(CustomAccentColor)),
            _ => ("#FFFF7A1A", "#FFFF9A4D", "#FF55C7F4")
        };
        SetBrush("AccentBrush", accent); SetBrush("AccentSoftBrush", soft); SetBrush("CyanBrush", cyan);
        var background = _settings.BackgroundMode switch
        {
            "White" => ("#FFF5F7FA", "#FFFFFFFF", "#FFE8EDF3", "#FF111827", "#FF526174", "#FFD2D9E2"),
            "Black" => ("#FF111111", "#FF1D1D1D", "#FF292929", "#FFF4F4F4", "#FFB5B5B5", "#FF3C3C3C"),
            "OLED" => ("#FF000000", "#FF090909", "#FF141414", "#FFF4F4F4", "#FFAAAAAA", "#FF292929"),
            "Custom gradient" => (CustomBackgroundStartColor, CustomBackgroundStartColor, CustomBackgroundEndColor, ContrastText(CustomBackgroundStartColor, CustomBackgroundEndColor), ContrastText(CustomBackgroundStartColor, CustomBackgroundEndColor), CustomBackgroundEndColor),
            _ => ("#FF0B1320", "#FF15263A", "#FF1B3047", "#FFF3F6FA", "#FF92A4B8", "#FF2B4057")
        };
        SetBrush("InkBrush", background.Item1); SetBrush("PanelBrush", background.Item2); SetBrush("PanelRaisedBrush", background.Item3);
        SetBrush("TextBrush", background.Item4); SetBrush("MutedBrush", background.Item5); SetBrush("BorderBrush", background.Item6);
        SetBrush("ActionTextBrush", ContrastText(accent));
        var iconColor = _settings.BackgroundMode == "White" || (_settings.BackgroundMode == "Custom gradient" && ContrastText(CustomBackgroundStartColor, CustomBackgroundEndColor) == "#FF111827")
            ? Darken(accent) : soft;
        SetBrush("IconBrush", iconColor);
        var gradient = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(background.Item2), (Color)ColorConverter.ConvertFromString(background.Item3), 35);
        Application.Current.Resources["AppBackgroundBrush"] = gradient;
        Application.Current.Resources["ContentBackgroundBrush"] = gradient;
    }

    private static void SetBrush(string key, string value)
    {
        var color = (Color)ColorConverter.ConvertFromString(value);
        Application.Current.Resources[key] = new SolidColorBrush(color);
    }
    private static string ContrastText(string hex) => ContrastText(hex, hex);
    private static string ContrastText(string first, string second)
    {
        var a=(Color)ColorConverter.ConvertFromString(first); var b=(Color)ColorConverter.ConvertFromString(second);
        var samples = Enumerable.Range(0, 5).Select(i => Mix(a, b, i / 4d)).ToArray();
        var black = samples.Min(c => Contrast(c, Colors.Black));
        var white = samples.Min(c => Contrast(c, Colors.White));
        return black >= white ? "#FF111827" : "#FFFFFFFF";
    }
    private static Color Mix(Color a, Color b, double t) => Color.FromRgb((byte)(a.R+(b.R-a.R)*t),(byte)(a.G+(b.G-a.G)*t),(byte)(a.B+(b.B-a.B)*t));
    private static double Contrast(Color a, Color b) { static double L(Color c) { static double C(byte x) { var v=x/255d; return v<=0.04045?v/12.92:Math.Pow((v+0.055)/1.055,2.4); } return 0.2126*C(c.R)+0.7152*C(c.G)+0.0722*C(c.B); } var x=L(a); var y=L(b); return (Math.Max(x,y)+0.05)/(Math.Min(x,y)+0.05); }
    private static string Darken(string hex) { var c=(Color)ColorConverter.ConvertFromString(hex); return Color.FromRgb((byte)(c.R*0.34),(byte)(c.G*0.34),(byte)(c.B*0.34)).ToString(); }
    private void UpdateLogo(string scheme)
    {
        if (_whiteLogoBase is null)
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Resources", "Logos", "Icon-White.jpg");
            var source = new BitmapImage(new Uri(path)); source.Freeze(); _whiteLogoBase = source;
        }
        var scale = 64d / _whiteLogoBase.PixelWidth;
        var scaled = new TransformedBitmap(_whiteLogoBase, new ScaleTransform(scale, scale));
        var converted = new FormatConvertedBitmap(scaled, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[converted.PixelWidth * converted.PixelHeight * 4];
        converted.CopyPixels(pixels, converted.PixelWidth * 4, 0);
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var b = pixels[i]; var g = pixels[i + 1]; var r = pixels[i + 2];
            var luma = (0.2126 * r + 0.7152 * g + 0.0722 * b) / 255.0;
            var tint = (Color)ColorConverter.ConvertFromString(scheme == "Custom" ? CustomAccentColor : SchemeAccent(scheme));
            if (luma > 0.1)
            {
                var brightness = Math.Clamp(luma * 1.2, 0, 1);
                pixels[i] = (byte)(tint.B * brightness);
                pixels[i + 1] = (byte)(tint.G * brightness);
                pixels[i + 2] = (byte)(tint.R * brightness);
            }
        }
        var image = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, 96, 96, PixelFormats.Bgra32, null, pixels, converted.PixelWidth * 4);
        image.Freeze();
        Application.Current.Resources["FlowXLogo"] = image;
        OnPropertyChanged(nameof(LogoSource));
    }
    public BitmapSource LogoSource => (BitmapSource)Application.Current.Resources["FlowXLogo"];
    public BitmapSource TaskbarIconSource
    {
        get
        {
            if (SelectedScheme == "Custom") return LogoSource;
            if (TaskbarIcons.TryGetValue(SelectedScheme, out var cached)) return cached;
            var path = Path.Combine(AppContext.BaseDirectory, "Resources", "Logos", $"Icon-{SelectedScheme}.ico");
            try
            {
                var decoder = BitmapDecoder.Create(new Uri(path), BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                var icon = decoder.Frames.OrderByDescending(frame => frame.PixelWidth * frame.PixelHeight).First();
                icon.Freeze();
                TaskbarIcons[SelectedScheme] = icon;
                return icon;
            }
            catch { return LogoSource; }
        }
    }
    private static string SettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "settings.json");
    private static UserSettings LoadSettings()
    {
        try { return JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(SettingsPath)) ?? new UserSettings(); }
        catch { return new UserSettings(); }
    }
    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(_settings));
    }
    private static string SchemeAccent(string scheme) => scheme switch { "Ocean" => "#FF28A9E0", "Violet" => "#FF9A70F5", "Emerald" => "#FF36BD8A", "White" => "#FFE3EAF2", _ => "#FFFF7A1A" };
    private static string Brighten(string color)
    {
        var c=(Color)ColorConverter.ConvertFromString(color);
        return Color.FromArgb(255,(byte)Math.Min(255,c.R+55),(byte)Math.Min(255,c.G+55),(byte)Math.Min(255,c.B+55)).ToString();
    }
    private static bool IsKnownScheme(string? scheme) => scheme is "Ember" or "Ocean" or "Violet" or "Emerald" or "White" or "Custom";
    private sealed class UserSettings { public string Scheme { get; set; } = "Ember"; public string CustomAccentColor { get; set; } = "#FF6688FF"; public string BackgroundMode { get; set; } = "Dark"; public string CustomBackgroundStartColor { get; set; } = "#FF142336"; public string CustomBackgroundEndColor { get; set; } = "#FF26394E"; public bool TrayEnabled { get; set; } = true; public bool SoundEffectsEnabled { get; set; } public bool StartWithWindows { get; set; } }
}
