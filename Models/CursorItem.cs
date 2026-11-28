using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using flowX.Services;

namespace flowX.Models;

public sealed class CursorItem : INotifyPropertyChanged
{
    private bool _isFavorite;
    private BitmapSource? _previewImage;
    private bool _previewGenerated;

    public CursorItem(string name, string path, string format, Cursor cursor, bool isBuiltIn = false, string packName = "Imported", bool isFavorite = false)
    {
        Name = name;
        Path = path;
        Format = format;
        Cursor = cursor;
        IsBuiltIn = isBuiltIn;
        PackName = packName;
        _isFavorite = isFavorite;
    }

    public string Name { get; }
    public string Path { get; }
    public string Format { get; }
    public Cursor Cursor { get; }
    public bool IsBuiltIn { get; }
    public string PackName { get; }
    public BitmapSource? PreviewImage
    {
        get
        {
            if (!_previewGenerated)
            {
                _previewImage = IsBuiltIn ? null : CursorPreviewRenderer.Render(Path);
                _previewGenerated = true;
            }
            return _previewImage;
        }
    }
    public string PreviewGlyph => Name switch
    {
        "Precision Cross" => "＋",
        "Text Select" => "Ⅰ",
        "Hand Link" => "☝",
        "Wait" => "◌",
        "Move" => "✥",
        _ => "↖"
    };
    public bool IsFavorite
    {
        get => _isFavorite;
        set { if (_isFavorite == value) return; _isFavorite = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFavorite))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public void RefreshPreviewImage()
    {
        _previewImage = null;
        _previewGenerated = false;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PreviewImage)));
    }
}
