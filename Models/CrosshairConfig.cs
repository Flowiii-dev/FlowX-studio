using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace flowX.Models;

public sealed class CrosshairConfig : INotifyPropertyChanged
{
    private string _name = "Default";
    private string _description = "Balanced classic crosshair";
    private int _version = 1;
    private double _lineLength = 10;
    private double _thickness = 2;
    private double _centerGap = 4;
    private double _rotation;
    private bool _tStyle;
    private double _outlineThickness = 1;
    private string _color = "#FFFFFFFF";
    private string _outlineColor = "#FF101820";
    private double _opacity = 1;
    private double _offsetX;
    private double _offsetY;
    private bool _centerDotEnabled;
    private double _centerDotSize = 2;
    private string _centerDotColor = "#FFFFFFFF";
    private bool _imageMode;
    private string? _imagePath;
    private double _imageScale = 1;
    private bool _scopeEnabled;
    private double _scopeRadius = 36;
    private int _scopeTickCount = 8;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get => _name; set => Set(ref _name, value ?? "Custom"); }
    public string Description { get => _description; set => Set(ref _description, value ?? string.Empty); }
    public int Version { get => _version; set => Set(ref _version, Math.Max(1, value)); }
    public double LineLength { get => _lineLength; set => Set(ref _lineLength, Clamp(value, 0, 80)); }
    public double Thickness { get => _thickness; set => Set(ref _thickness, Clamp(value, 1, 16)); }
    public double CenterGap { get => _centerGap; set => Set(ref _centerGap, Clamp(value, 0, 40)); }
    public double Rotation { get => _rotation; set => Set(ref _rotation, Clamp(value, 0, 360)); }
    public bool TStyle { get => _tStyle; set => Set(ref _tStyle, value); }
    public double OutlineThickness { get => _outlineThickness; set => Set(ref _outlineThickness, Clamp(value, 0, 8)); }
    public string Color { get => _color; set => Set(ref _color, NormalizeColor(value, "#FFFFFFFF")); }
    public string OutlineColor { get => _outlineColor; set => Set(ref _outlineColor, NormalizeColor(value, "#FF101820")); }
    public double Opacity { get => _opacity; set => Set(ref _opacity, Clamp(value, 0.05, 1)); }
    public double OffsetX { get => _offsetX; set => Set(ref _offsetX, Clamp(value, -2000, 2000)); }
    public double OffsetY { get => _offsetY; set => Set(ref _offsetY, Clamp(value, -2000, 2000)); }
    public bool CenterDotEnabled { get => _centerDotEnabled; set => Set(ref _centerDotEnabled, value); }
    public double CenterDotSize { get => _centerDotSize; set => Set(ref _centerDotSize, Clamp(value, 1, 20)); }
    public string CenterDotColor { get => _centerDotColor; set => Set(ref _centerDotColor, NormalizeColor(value, "#FFFFFFFF")); }
    public bool ImageMode { get => _imageMode; set => Set(ref _imageMode, value); }
    public string? ImagePath { get => _imagePath; set => Set(ref _imagePath, value); }
    public double ImageScale { get => _imageScale; set => Set(ref _imageScale, Clamp(value, 0.1, 5)); }
    public bool ScopeEnabled { get => _scopeEnabled; set => Set(ref _scopeEnabled, value); }
    public double ScopeRadius { get => _scopeRadius; set => Set(ref _scopeRadius, Clamp(value, 8, 150)); }
    public int ScopeTickCount { get => _scopeTickCount; set => Set(ref _scopeTickCount, Math.Clamp(value, 0, 48)); }

    public CrosshairConfig Clone() => new()
    {
        Name = Name, Description = Description, Version = Version,
        LineLength = LineLength, Thickness = Thickness, CenterGap = CenterGap, Rotation = Rotation, TStyle = TStyle,
        OutlineThickness = OutlineThickness, Color = Color, OutlineColor = OutlineColor,
        Opacity = Opacity, OffsetX = OffsetX, OffsetY = OffsetY,
        CenterDotEnabled = CenterDotEnabled, CenterDotSize = CenterDotSize,
        CenterDotColor = CenterDotColor, ImageMode = ImageMode, ImagePath = ImagePath,
        ImageScale = ImageScale, ScopeEnabled = ScopeEnabled, ScopeRadius = ScopeRadius, ScopeTickCount = ScopeTickCount
    };

    public void CopyFrom(CrosshairConfig source)
    {
        Name = source.Name; Description = source.Description; Version = source.Version;
        LineLength = source.LineLength; Thickness = source.Thickness; CenterGap = source.CenterGap; Rotation = source.Rotation; TStyle = source.TStyle;
        OutlineThickness = source.OutlineThickness; Color = source.Color; OutlineColor = source.OutlineColor;
        Opacity = source.Opacity; OffsetX = source.OffsetX; OffsetY = source.OffsetY;
        CenterDotEnabled = source.CenterDotEnabled; CenterDotSize = source.CenterDotSize;
        CenterDotColor = source.CenterDotColor; ImageMode = source.ImageMode; ImagePath = source.ImagePath;
        ImageScale = source.ImageScale; ScopeEnabled = source.ScopeEnabled; ScopeRadius = source.ScopeRadius; ScopeTickCount = source.ScopeTickCount;
    }

    private static double Clamp(double value, double min, double max) => double.IsFinite(value) ? Math.Clamp(value, min, max) : min;
    private static string NormalizeColor(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value)) return fallback;
        var text = value.Trim();
        if (!text.StartsWith('#')) text = "#" + text;
        if (text.Length == 7) text = "#FF" + text[1..];
        if (text.Length == 9 && text.Skip(1).All(Uri.IsHexDigit)) return text.ToUpperInvariant();
        return fallback;
    }
    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

