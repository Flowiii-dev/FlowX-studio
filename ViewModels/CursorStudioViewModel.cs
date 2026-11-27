using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Input;
using Microsoft.Win32;
using System.Windows;
using System.IO.Compression;
using System.Diagnostics;
using flowX.Models;

namespace flowX.ViewModels;

public sealed class CursorStudioViewModel : ViewModelBase
{
    private CursorItem? _selectedCursor;
    private string _status = "Cursor packs are saved in your FlowX cursor folder. Import individual files or a ZIP pack.";
    private readonly FileSystemWatcher _downloadsWatcher;
    private readonly HashSet<string> _seenDownloads = new(StringComparer.OrdinalIgnoreCase);
    private static string CursorFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "Cursors");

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
        ImportZipCommand = new RelayCommand(_ => ImportZip());
        OpenCursorFolderCommand = new RelayCommand(_ => OpenCursorFolder());
        ApplyCommand = new RelayCommand(_ => Apply(), _ => SelectedCursor is not null);
        RemoveCommand = new RelayCommand(_ => Remove(), _ => SelectedCursor is { IsBuiltIn: false });
        ResetCommand = new RelayCommand(_ => Reset());
        Directory.CreateDirectory(CursorFolder);
        LoadCursorFolder();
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
    public string CursorFolderPath => CursorFolder;
    public RelayCommand ImportCommand { get; }
    public RelayCommand ImportZipCommand { get; }
    public RelayCommand OpenCursorFolderCommand { get; }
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
            if (AddCursorFile(path, copyIntoLibrary: true)) added++;
        }
        Status = added > 0 ? $"Imported {added} cursor file(s) into your FlowX cursor folder." : "No valid cursor files were imported.";
    }

    private void ImportZip()
    {
        var dialog = new OpenFileDialog { Title = "Import a cursor ZIP pack", Filter = "Cursor pack archive|*.zip", Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        var totalAdded = 0;
        var skipped = 0;
        foreach (var archivePath in dialog.FileNames)
        {
            try
            {
                using var archive = ZipFile.OpenRead(archivePath);
                var cursorEntries = archive.Entries.Where(e => IsCursorExtension(Path.GetExtension(e.Name))).ToArray();
                if (cursorEntries.Length > 500 || cursorEntries.Sum(e => e.Length) > 256L * 1024 * 1024)
                {
                    skipped++;
                    continue;
                }

                var packName = SanitizeFolderName(Path.GetFileNameWithoutExtension(archivePath));
                var packFolder = GetUniqueDirectory(Path.Combine(CursorFolder, packName));
                Directory.CreateDirectory(packFolder);
                foreach (var entry in cursorEntries)
                {
                    if (entry.Length is <= 0 or > 32L * 1024 * 1024) { skipped++; continue; }
                    var fileName = Path.GetFileName(entry.Name);
                    if (string.IsNullOrWhiteSpace(fileName)) { skipped++; continue; }
                    var destination = GetUniqueFilePath(Path.Combine(packFolder, fileName));
                    try
                    {
                        using (var source = entry.Open())
                        using (var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            source.CopyTo(target);
                        if (AddCursorFile(destination, copyIntoLibrary: false)) totalAdded++;
                        else skipped++;
                    }
                    catch { skipped++; }
                }
            }
            catch (Exception ex) { Status = $"Could not open {Path.GetFileName(archivePath)}: {ex.Message}"; }
        }
        Status = totalAdded > 0
            ? $"Imported {totalAdded} cursor file(s) into separate pack folders.{(skipped > 0 ? $" Skipped {skipped} unsupported or invalid file(s)." : string.Empty)}"
            : "No valid .cur or .ani files were found in the selected ZIP pack(s).";
    }

    private void LoadCursorFolder()
    {
        foreach (var file in Directory.EnumerateFiles(CursorFolder, "*.*", SearchOption.AllDirectories))
            if (IsCursorExtension(Path.GetExtension(file))) AddCursorFile(file, copyIntoLibrary: false, select: false);
        if (Cursors.Count > 7) Status = $"Loaded {Cursors.Count - 7} cursor file(s) from your FlowX cursor folder.";
    }

    private bool AddCursorFile(string sourcePath, bool copyIntoLibrary, bool select = true)
    {
        var extension = Path.GetExtension(sourcePath);
        if (!IsCursorExtension(extension)) return false;
        var storedPath = sourcePath;
        try
        {
            if (copyIntoLibrary && !IsInsideCursorFolder(sourcePath))
            {
                var destination = GetUniqueFilePath(Path.Combine(CursorFolder, Path.GetFileName(sourcePath)));
                File.Copy(sourcePath, destination);
                storedPath = destination;
            }
            using var stream = File.OpenRead(storedPath);
            var cursor = new Cursor(stream);
            if (Cursors.Any(x => string.Equals(x.Path, storedPath, StringComparison.OrdinalIgnoreCase))) return false;
            var item = new CursorItem(Path.GetFileNameWithoutExtension(storedPath), storedPath, extension.TrimStart('.').ToUpperInvariant(), cursor);
            Cursors.Add(item);
            if (select) SelectedCursor = item;
            return true;
        }
        catch (Exception ex)
        {
            Status = $"Could not load {Path.GetFileName(sourcePath)}: {ex.Message}";
            return false;
        }
    }

    private void OpenCursorFolder()
    {
        Directory.CreateDirectory(CursorFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", CursorFolder) { UseShellExecute = true });
    }

    private static bool IsCursorExtension(string extension) => extension.Equals(".cur", StringComparison.OrdinalIgnoreCase) || extension.Equals(".ani", StringComparison.OrdinalIgnoreCase);
    private static bool IsInsideCursorFolder(string path) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(CursorFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    private static string GetUniqueDirectory(string path) { var candidate = path; var index = 2; while (Directory.Exists(candidate)) candidate = $"{path} ({index++})"; return candidate; }
    private static string GetUniqueFilePath(string path) { if (!File.Exists(path)) return path; var dir = Path.GetDirectoryName(path)!; var name = Path.GetFileNameWithoutExtension(path); var ext = Path.GetExtension(path); var index = 2; string candidate; do { candidate = Path.Combine(dir, $"{name} ({index++}){ext}" ); } while (File.Exists(candidate)); return candidate; }
    private static string SanitizeFolderName(string name) { foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_'); return string.IsNullOrWhiteSpace(name) ? "Cursor Pack" : name; }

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
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (!_seenDownloads.Add(path)) return;
                        if (AddCursorFile(path, copyIntoLibrary: true))
                            Status = $"Added {Path.GetFileNameWithoutExtension(path)} from Downloads to your FlowX cursor folder.";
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
