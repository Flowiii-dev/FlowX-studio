using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using Microsoft.Win32;
using System.Windows;
using flowX.Models;

namespace flowX.ViewModels;

public sealed class CursorStudioViewModel : ViewModelBase
{
    private CursorItem? _selectedCursor;
    private string _status = "Seven prebuilt pointers are ready. Download a .cur or .ani file to Downloads and it will appear here automatically.";
    private readonly FileSystemWatcher _downloadsWatcher;
    private readonly HashSet<string> _seenDownloads = new(StringComparer.OrdinalIgnoreCase);

    public CursorStudioViewModel()
    {
        Cursors = new ObservableCollection<CursorItem>
        {
            new("Classic Arrow", "system://arrow", "PREBUILT · STILL", System.Windows.Input.Cursors.Arrow, true),
            new("Precision Cross", "system://cross", "PREBUILT · STILL", System.Windows.Input.Cursors.Cross, true),
            new("Text Select", "system://ibeam", "PREBUILT · STILL", System.Windows.Input.Cursors.IBeam, true),
            new("Hand Link", "system://hand", "PREBUILT · STILL", System.Windows.Input.Cursors.Hand, true),
            new("Wait", "system://wait", "PREBUILT · ANIMATED", System.Windows.Input.Cursors.Wait, true),
            new("Working", "system://appstarting", "PREBUILT · ANIMATED", System.Windows.Input.Cursors.AppStarting, true),
            new("Move", "system://sizeall", "PREBUILT · STILL", System.Windows.Input.Cursors.SizeAll, true)
        };
        _selectedCursor = Cursors[0];
        ImportCommand = new RelayCommand(_ => Import());
        ApplyCommand = new RelayCommand(_ => Apply(), _ => SelectedCursor is not null);
        RemoveCommand = new RelayCommand(_ => Remove(), _ => SelectedCursor is { IsBuiltIn: false });
        ResetCommand = new RelayCommand(_ => Reset());
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(downloads);
        _downloadsWatcher = new FileSystemWatcher(downloads) { Filter = "*.*", NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
        _downloadsWatcher.Created += (_, e) => QueueDownloadedCursor(e.FullPath);
        _downloadsWatcher.Renamed += (_, e) => QueueDownloadedCursor(e.FullPath);
    }

    public ObservableCollection<CursorItem> Cursors { get; }
    public CursorItem? SelectedCursor
    {
        get => _selectedCursor;
        set { if (Set(ref _selectedCursor, value)) { ApplyCommand.NotifyCanExecuteChanged(); RemoveCommand.NotifyCanExecuteChanged(); OnPropertyChanged(nameof(PreviewCursor)); } }
    }
    public Cursor PreviewCursor => SelectedCursor?.Cursor ?? System.Windows.Input.Cursors.Arrow;
    public string Status { get => _status; private set => Set(ref _status, value); }
    public RelayCommand ImportCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ResetCommand { get; }

    private void Import()
    {
        var dialog = new OpenFileDialog { Title = "Import cursor files", Filter = "Windows cursor files|*.cur;*.ani|Static cursor|*.cur|Animated cursor|*.ani", Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        var added = 0;
        foreach (var path in dialog.FileNames)
        {
            try
            {
                using var stream = File.OpenRead(path);
                var cursor = new Cursor(stream);
                var item = new CursorItem(Path.GetFileNameWithoutExtension(path), path, Path.GetExtension(path).TrimStart('.').ToUpperInvariant(), cursor);
                Cursors.Add(item); SelectedCursor = item; added++;
            }
            catch (Exception ex) { Status = $"Could not load {Path.GetFileName(path)}: {ex.Message}"; }
        }
        if (added > 0) Status = $"Imported {added} cursor file(s). Hover the preview to inspect the selected pointer.";
    }

    private async void QueueDownloadedCursor(string path)
    {
        var extension = Path.GetExtension(path);
        if (!extension.Equals(".cur", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".ani", StringComparison.OrdinalIgnoreCase)) return;
        await Task.Delay(900);
        long previousLength = -1;
        try
        {
            for (var attempt = 0; attempt < 12; attempt++)
            {
                try
                {
                    var length = new FileInfo(path).Length;
                    if (length == 0 || length != previousLength) { previousLength = length; await Task.Delay(500); continue; }
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    var cursor = new Cursor(stream);
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (!_seenDownloads.Add(path) || Cursors.Any(x => string.Equals(x.Path, path, StringComparison.OrdinalIgnoreCase))) return;
                        var item = new CursorItem(Path.GetFileNameWithoutExtension(path), path, extension.TrimStart('.').ToUpperInvariant(), cursor);
                        Cursors.Add(item); SelectedCursor = item;
                        Status = $"Added {item.Name} from Downloads. It is ready to preview.";
                    });
                    return;
                }
                catch (Exception) { await Task.Delay(500); }
            }
            await Application.Current.Dispatcher.InvokeAsync(() => Status = $"Could not load {Path.GetFileName(path)}. Check that the download is a valid Windows .cur or .ani file.");
        }
        catch (Exception ex) { await Application.Current.Dispatcher.InvokeAsync(() => Status = $"Could not add {Path.GetFileName(path)}: {ex.Message}"); }
    }
    private void Apply()
    {
        if (SelectedCursor is null || SelectedCursor.IsBuiltIn) return;
        Mouse.OverrideCursor = SelectedCursor.Cursor;
        Status = $"{SelectedCursor.Name} is active inside flowX. Restore the normal pointer with the reset button.";
    }
    private void Remove()
    {
        if (SelectedCursor is null) return;
        if (ReferenceEquals(Mouse.OverrideCursor, SelectedCursor.Cursor)) Mouse.OverrideCursor = null;
        Cursors.Remove(SelectedCursor); SelectedCursor = Cursors.FirstOrDefault();
        Status = "Cursor removed from this session.";
    }
    private void Reset() { Mouse.OverrideCursor = null; Status = "Normal pointer restored."; }
}
