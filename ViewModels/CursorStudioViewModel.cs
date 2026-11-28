using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;
using flowX.Models;

namespace flowX.ViewModels;

public sealed record CursorRole(string Label, string RegistryName, int? SystemCursorId = null);

public sealed class CursorStudioViewModel : ViewModelBase
{
    private readonly ObservableCollection<CursorItem> _allCursors = [];
    private readonly FileSystemWatcher _downloadsWatcher;
    private readonly HashSet<string> _seenDownloads = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _favoritePaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _roleCursorPaths = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Cursor> _roleCursors = new(StringComparer.OrdinalIgnoreCase);
    private CursorItem? _selectedCursor;
    private CursorPack? _selectedPack;
    private CursorRole? _selectedRole;
    private string _status = "Pick a cursor pack on the left. Hover each tile to preview, then choose an action.";
    private bool _isUsingSelectedCursor;
    private bool _isImportingZip;
    private bool _isLoadingLibrary;
    private int _cursorPage;
    private const int CursorPageSize = 48;

    private static string CursorFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "Cursors");
    private static string FavoritesPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "cursor-favorites.json");
    private static string RoleMappingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "cursor-role-mappings.json");
    private static string SystemCursorBackupPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "windows-cursor-backup.json");
    private const uint SpiSetCursors = 0x0057;
    private const uint SpifUpdateIniFile = 0x0001;
    private const uint SpifSendChange = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfo(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadCursorFromFile(string fileName);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSystemCursor(IntPtr cursor, uint id);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyCursor(IntPtr cursor);

    private static readonly CursorRole[] AvailableRoles =
    [
        new("Normal Select", "Arrow", 32512), new("Help Select", "Help"), new("Working in Background", "AppStarting", 32650),
        new("Busy", "Wait", 32514), new("Precision Select", "Crosshair", 32515), new("Text Select", "IBeam", 32513),
        new("Handwriting", "NWPen"), new("Unavailable", "No", 32648), new("Vertical Resize", "SizeNS", 32645),
        new("Horizontal Resize", "SizeWE", 32644), new("Diagonal Resize 1", "SizeNWSE", 32642),
        new("Diagonal Resize 2", "SizeNESW", 32643), new("Move", "SizeAll", 32646), new("Alternate Select", "UpArrow", 32516),
        new("Link Select", "Hand", 32649)
    ];

    public CursorStudioViewModel()
    {
        Packs = [];
        Cursors = _allCursors;
        VisibleCursors = [];
        CursorRoles = new ObservableCollection<CursorRole>(AvailableRoles);
        _selectedRole = CursorRoles[0];

        _allCursors.Add(new("Classic Arrow", "system://arrow", "SYSTEM · STILL", System.Windows.Input.Cursors.Arrow, true, "Built-in"));
        _allCursors.Add(new("Precision Cross", "system://cross", "SYSTEM · STILL", System.Windows.Input.Cursors.Cross, true, "Built-in"));
        _allCursors.Add(new("Text Select", "system://ibeam", "SYSTEM · STILL", System.Windows.Input.Cursors.IBeam, true, "Built-in"));
        _allCursors.Add(new("Hand Link", "system://hand", "SYSTEM · STILL", System.Windows.Input.Cursors.Hand, true, "Built-in"));
        _allCursors.Add(new("Wait", "system://wait", "SYSTEM · ANIMATED", System.Windows.Input.Cursors.Wait, true, "Built-in"));
        _allCursors.Add(new("Working", "system://appstarting", "SYSTEM · ANIMATED", System.Windows.Input.Cursors.AppStarting, true, "Built-in"));
        _allCursors.Add(new("Move", "system://sizeall", "SYSTEM · STILL", System.Windows.Input.Cursors.SizeAll, true, "Built-in"));

        LoadFavorites();
        Directory.CreateDirectory(CursorFolder);
        LoadRoleMappings();
        RefreshPacks();

        SelectCursorCommand = new RelayCommand(item => { if (item is CursorItem cursor) SelectedCursor = cursor; });
        UseCommand = new RelayCommand(_ => UseCursor(), _ => SelectedCursor is not null);
        SetAsCommand = new RelayCommand(_ => SetAsRole(), _ => SelectedCursor is { IsBuiltIn: false } && SelectedRole is not null);
        FavoriteCommand = new RelayCommand(_ => ToggleFavorite(), _ => SelectedCursor is not null);
        TutorialCommand = new RelayCommand(_ => ShowTutorial());
        ImportCommand = new RelayCommand(_ => Import());
        ImportZipCommand = new RelayCommand(_ => _ = ImportZipAsync(), _ => !_isImportingZip && !_isLoadingLibrary);
        PreviousCursorPageCommand = new RelayCommand(_ => ChangeCursorPage(-1), _ => _cursorPage > 0);
        NextCursorPageCommand = new RelayCommand(_ => ChangeCursorPage(1), _ => _cursorPage + 1 < PageCount);
        OpenCursorFolderCommand = new RelayCommand(_ => OpenCursorFolder());
        RemoveCommand = new RelayCommand(_ => Remove(), _ => SelectedCursor is { IsBuiltIn: false });
        ResetCommand = new RelayCommand(_ => Reset());
        RestoreSystemCursorsCommand = new RelayCommand(_ => RestoreSystemCursors(), _ => File.Exists(SystemCursorBackupPath));

        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        Directory.CreateDirectory(downloads);
        _downloadsWatcher = new FileSystemWatcher(downloads) { Filter = "*.*", NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
        _downloadsWatcher.Created += (_, e) => QueueDownloadedCursor(e.FullPath);
        _downloadsWatcher.Renamed += (_, e) => QueueDownloadedCursor(e.FullPath);
        SettingsViewModel.ThemeChanged += _ =>
        {
            foreach (var cursor in _allCursors) cursor.RefreshPreviewImage();
        };

        _ = LoadCursorFolderAsync();
    }

    public ObservableCollection<CursorItem> Cursors { get; }
    public ObservableCollection<CursorItem> VisibleCursors { get; }
    public ObservableCollection<CursorPack> Packs { get; }
    public ObservableCollection<CursorRole> CursorRoles { get; }

    public CursorPack? SelectedPack
    {
        get => _selectedPack;
        set
        {
            if (!Set(ref _selectedPack, value)) return;
            _cursorPage = 0;
            OnPropertyChanged(nameof(SelectedPackCount));
            OnPropertyChanged(nameof(SelectedPackTitle));
            UpdateVisibleCursors();
        }
    }
    public int SelectedPackCount => SelectedPack?.Cursors.Count ?? 0;
    public string SelectedPackTitle => SelectedPack?.Name ?? "Cursor Library";
    public int PageCount => Math.Max(1, (SelectedPackCount + CursorPageSize - 1) / CursorPageSize);
    public string CursorPageSummary => $"{_cursorPage + 1} / {PageCount}";

    public CursorItem? SelectedCursor
    {
        get => _selectedCursor;
        set
        {
            if (!Set(ref _selectedCursor, value)) return;
            OnPropertyChanged(nameof(PreviewCursor));
            OnPropertyChanged(nameof(FavoriteButtonLabel));
            UseCommand?.NotifyCanExecuteChanged();
            SetAsCommand?.NotifyCanExecuteChanged();
            FavoriteCommand?.NotifyCanExecuteChanged();
            RemoveCommand?.NotifyCanExecuteChanged();
        }
    }
    public CursorRole? SelectedRole
    {
        get => _selectedRole;
        set { if (Set(ref _selectedRole, value)) SetAsCommand?.NotifyCanExecuteChanged(); }
    }
    public Cursor PreviewCursor => SelectedCursor?.Cursor ?? System.Windows.Input.Cursors.Arrow;
    public bool IsUsingSelectedCursor => _isUsingSelectedCursor;
    public string FavoriteButtonLabel => SelectedCursor?.IsFavorite == true ? "♥  Remove favorite" : "♡  Add favorite";
    public string Status { get => _status; private set => Set(ref _status, value); }
    public string CursorFolderPath => CursorFolder;

    public RelayCommand SelectCursorCommand { get; }
    public RelayCommand UseCommand { get; }
    public RelayCommand SetAsCommand { get; }
    public RelayCommand FavoriteCommand { get; }
    public RelayCommand TutorialCommand { get; }
    public RelayCommand ImportCommand { get; }
    public RelayCommand ImportZipCommand { get; }
    public RelayCommand PreviousCursorPageCommand { get; }
    public RelayCommand NextCursorPageCommand { get; }
    public RelayCommand OpenCursorFolderCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand RestoreSystemCursorsCommand { get; }

    private void Import()
    {
        var dialog = new OpenFileDialog { Title = "Import cursor files", Filter = "Windows cursor files|*.cur;*.ani|Static cursor|*.cur|Animated cursor|*.ani", Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        var added = dialog.FileNames.Count(path => AddCursorFile(path, copyIntoLibrary: true));
        RefreshPacks();
        SelectCurrentCursorPack();
        Status = added > 0 ? $"Imported {added} cursor file(s) into the Imported pack." : "No valid cursor files were imported.";
    }

    private async Task ImportZipAsync()
    {
        var dialog = new OpenFileDialog { Title = "Import cursor ZIP packs", Filter = "Cursor pack archive|*.zip", Multiselect = true, CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        _isImportingZip = true;
        ImportZipCommand.NotifyCanExecuteChanged();
        Status = "Importing cursor pack(s)… FlowX will stay responsive while the ZIP files are read.";
        try
        {
            var extracted = await Task.Run(() => ExtractCursorArchives(dialog.FileNames));
            var totalAdded = 0;
            var skipped = extracted.Skipped;
            CursorItem? lastImported = null;
            for (var i = 0; i < extracted.Files.Count; i++)
            {
                var path = extracted.Files[i];
                if (AddCursorFile(path, copyIntoLibrary: false, select: false))
                {
                    totalAdded++;
                    lastImported = _allCursors[^1];
                }
                else skipped++;

                if ((i + 1) % 8 == 0 || i + 1 == extracted.Files.Count)
                {
                    Status = $"Loading cursor previews… {i + 1} of {extracted.Files.Count}";
                    await Task.Yield();
                }
            }

            if (lastImported is not null) SelectedCursor = lastImported;
            RefreshPacks();
            SelectCurrentCursorPack();
            var errors = extracted.Errors.Count > 0 ? $" {extracted.Errors[0]}" : string.Empty;
            Status = totalAdded > 0
                ? $"Imported {totalAdded} cursor(s) into pack folders.{(skipped > 0 ? $" Skipped {skipped} unsupported or invalid file(s)." : string.Empty)}{errors}"
                : $"No valid .cur or .ani files were found in the selected ZIP pack(s).{errors}";
        }
        catch (Exception ex) { Status = $"ZIP import failed: {ex.Message}"; }
        finally
        {
            _isImportingZip = false;
            ImportZipCommand.NotifyCanExecuteChanged();
        }
    }

    private static (List<string> Files, int Skipped, List<string> Errors) ExtractCursorArchives(IEnumerable<string> archivePaths)
    {
        var files = new List<string>();
        var skipped = 0;
        var errors = new List<string>();
        foreach (var archivePath in archivePaths)
        {
            try
            {
                using var archive = ZipFile.OpenRead(archivePath);
                var entries = archive.Entries.Where(e => IsCursorExtension(Path.GetExtension(e.Name))).ToArray();
                if (entries.Length > 500 || entries.Sum(e => e.Length) > 256L * 1024 * 1024)
                {
                    skipped++;
                    errors.Add($"{Path.GetFileName(archivePath)} exceeds the supported pack size.");
                    continue;
                }

                var packFolder = GetUniqueDirectory(Path.Combine(CursorFolder, SanitizeFolderName(Path.GetFileNameWithoutExtension(archivePath))));
                Directory.CreateDirectory(packFolder);
                foreach (var entry in entries)
                {
                    if (entry.Length is <= 0 or > 32L * 1024 * 1024) { skipped++; continue; }
                    var fileName = Path.GetFileName(entry.Name);
                    if (string.IsNullOrWhiteSpace(fileName)) { skipped++; continue; }
                    var destination = GetUniqueFilePath(Path.Combine(packFolder, fileName));
                    try
                    {
                        using var source = entry.Open();
                        using var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                        CopyZipEntry(source, target, entry.Length);
                        files.Add(destination);
                    }
                    catch
                    {
                        try { File.Delete(destination); } catch { }
                        skipped++;
                    }
                }
            }
            catch (Exception ex)
            {
                skipped++;
                errors.Add($"Could not open {Path.GetFileName(archivePath)}: {ex.Message}");
            }
        }
        return (files, skipped, errors);
    }

    private static void CopyZipEntry(Stream source, Stream destination, long expectedLength)
    {
        var buffer = new byte[81920];
        long total = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            if (total > expectedLength || total > 32L * 1024 * 1024)
                throw new InvalidDataException("A cursor file expanded beyond its declared size.");
            destination.Write(buffer, 0, read);
        }
        if (total != expectedLength) throw new InvalidDataException("A cursor file was incomplete.");
    }

    private void ChangeCursorPage(int offset)
    {
        var nextPage = Math.Clamp(_cursorPage + offset, 0, PageCount - 1);
        if (nextPage == _cursorPage) return;
        _cursorPage = nextPage;
        UpdateVisibleCursors();
    }

    private void UpdateVisibleCursors()
    {
        if (_cursorPage >= PageCount) _cursorPage = PageCount - 1;
        var pageItems = SelectedPack?.Cursors.Skip(_cursorPage * CursorPageSize).Take(CursorPageSize).ToArray() ?? [];
        VisibleCursors.Clear();
        foreach (var cursor in pageItems) VisibleCursors.Add(cursor);
        OnPropertyChanged(nameof(PageCount));
        OnPropertyChanged(nameof(CursorPageSummary));
        PreviousCursorPageCommand?.NotifyCanExecuteChanged();
        NextCursorPageCommand?.NotifyCanExecuteChanged();
    }

    private async Task LoadCursorFolderAsync()
    {
        _isLoadingLibrary = true;
        ImportZipCommand.NotifyCanExecuteChanged();
        try
        {
            var files = await Task.Run(() => Directory.EnumerateFiles(CursorFolder, "*.*", SearchOption.AllDirectories)
                .Where(file => IsCursorExtension(Path.GetExtension(file))).ToArray());
            for (var i = 0; i < files.Length; i++)
            {
                AddCursorFile(files[i], copyIntoLibrary: false, select: false);
                if ((i + 1) % 8 == 0 || i + 1 == files.Length)
                {
                    Status = $"Loading saved cursors… {i + 1} of {files.Length}";
                    await Task.Yield();
                }
            }
            if (files.Length > 0) Status = $"Loaded {files.Length} saved cursor file(s) from your packs.";
        }
        catch (Exception ex) { Status = $"Could not read the cursor library folder: {ex.Message}"; }
        finally
        {
            _isLoadingLibrary = false;
            RefreshPacks();
            ImportZipCommand.NotifyCanExecuteChanged();
        }
    }

    private bool AddCursorFile(string sourcePath, bool copyIntoLibrary, bool select = true)
    {
        var extension = Path.GetExtension(sourcePath);
        if (!IsCursorExtension(extension)) return false;
        try
        {
            var storedPath = sourcePath;
            if (copyIntoLibrary && !IsInsideCursorFolder(sourcePath))
            {
                storedPath = GetUniqueFilePath(Path.Combine(CursorFolder, Path.GetFileName(sourcePath)));
                File.Copy(sourcePath, storedPath);
            }
            using var stream = File.OpenRead(storedPath);
            var cursor = new Cursor(stream);
            if (_allCursors.Any(x => string.Equals(x.Path, storedPath, StringComparison.OrdinalIgnoreCase))) return false;
            var packName = GetPackName(storedPath);
            var isFavorite = _favoritePaths.Contains(storedPath);
            var item = new CursorItem(Path.GetFileNameWithoutExtension(storedPath), storedPath, extension.TrimStart('.').ToUpperInvariant(), cursor, packName: packName, isFavorite: isFavorite);
            _allCursors.Add(item);
            if (select) SelectedCursor = item;
            return true;
        }
        catch (Exception ex) { Status = $"Could not load {Path.GetFileName(sourcePath)}: {ex.Message}"; return false; }
    }

    private void RefreshPacks()
    {
        var keepName = SelectedPack?.Name;
        Packs.Clear();
        var favorites = _allCursors.Where(c => c.IsFavorite).ToArray();
        if (favorites.Length > 0) Packs.Add(new CursorPack("Favorites", favorites));
        foreach (var group in _allCursors.GroupBy(c => c.PackName)
                     .OrderBy(g => g.Key == "Built-in" ? 0 : 1)
                     .ThenBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase))
            Packs.Add(new CursorPack(group.Key, group));
        SelectedPack = Packs.FirstOrDefault(p => p.Name == keepName) ?? Packs.FirstOrDefault(p => p.Name == "Built-in") ?? Packs.FirstOrDefault();
        if (SelectedCursor is null && SelectedPack?.Cursors.Count > 0) SelectedCursor = SelectedPack.Cursors[0];
    }

    private void UseCursor()
    {
        if (SelectedCursor is null) return;
        _isUsingSelectedCursor = true;
        Status = $"{SelectedCursor.Name} is now used throughout FlowX.";
    }

    private void SetAsRole()
    {
        if (SelectedCursor is not { IsBuiltIn: false } cursor || SelectedRole is null) return;
        string? previousValue;
        try
        {
            using (var current = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
                previousValue = current?.GetValue(SelectedRole.RegistryName)?.ToString();
            SaveOriginalSystemCursorScheme();
            using (var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors", writable: true))
                key!.SetValue(SelectedRole.RegistryName, cursor.Path, RegistryValueKind.String);

            var applied = false;
            if (SelectedRole.SystemCursorId is int systemCursorId)
            {
                var nativeCursor = LoadCursorFromFile(cursor.Path);
                if (nativeCursor != IntPtr.Zero)
                {
                    applied = SetSystemCursor(nativeCursor, (uint)systemCursorId);
                    if (!applied) DestroyCursor(nativeCursor);
                }
            }
            if (!applied) applied = SystemParametersInfo(SpiSetCursors, 0, IntPtr.Zero, SpifUpdateIniFile | SpifSendChange);
            if (!applied)
            {
                var error = Marshal.GetLastWin32Error();
                using (var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors", writable: true))
                {
                    if (previousValue is null) key!.DeleteValue(SelectedRole.RegistryName, throwOnMissingValue: false);
                    else key!.SetValue(SelectedRole.RegistryName, previousValue, RegistryValueKind.String);
                }
                SystemParametersInfo(SpiSetCursors, 0, IntPtr.Zero, SpifUpdateIniFile | SpifSendChange);
                throw new System.ComponentModel.Win32Exception(error);
            }

            using var stream = File.OpenRead(cursor.Path);
            _roleCursorPaths[SelectedRole.RegistryName] = cursor.Path;
            _roleCursors[SelectedRole.RegistryName] = new Cursor(stream);
            SaveRoleMappings();
            Status = $"{cursor.Name} is now the Windows {SelectedRole.Label} cursor system-wide.";
        }
        catch (Exception ex) { Status = $"Could not set this cursor as {SelectedRole.Label}: {ex.Message}"; }
    }

    private static void SaveOriginalSystemCursorScheme()
    {
        if (File.Exists(SystemCursorBackupPath)) return;
        var original = new Dictionary<string, string?>();
        using (var key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
        {
            foreach (var role in AvailableRoles)
                original[role.RegistryName] = key?.GetValue(role.RegistryName)?.ToString();
        }
        Directory.CreateDirectory(Path.GetDirectoryName(SystemCursorBackupPath)!);
        File.WriteAllText(SystemCursorBackupPath, JsonSerializer.Serialize(original));
    }

    private void RestoreSystemCursors()
    {
        if (!File.Exists(SystemCursorBackupPath)) return;
        if (MessageBox.Show("Restore the Windows cursor roles to the scheme saved before FlowX first changed them?", "Restore Windows cursors", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            var original = JsonSerializer.Deserialize<Dictionary<string, string?>>(File.ReadAllText(SystemCursorBackupPath)) ?? [];
            using (var key = Registry.CurrentUser.CreateSubKey(@"Control Panel\Cursors", writable: true))
            {
                foreach (var role in AvailableRoles)
                {
                    if (!original.TryGetValue(role.RegistryName, out var value) || value is null)
                        key!.DeleteValue(role.RegistryName, throwOnMissingValue: false);
                    else
                        key!.SetValue(role.RegistryName, value, RegistryValueKind.String);
                }
            }
            if (!SystemParametersInfo(SpiSetCursors, 0, IntPtr.Zero, SpifUpdateIniFile | SpifSendChange))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            _roleCursorPaths.Clear();
            _roleCursors.Clear();
            SaveRoleMappings();
            OnPropertyChanged(nameof(RestoreSystemCursorsCommand));
            RestoreSystemCursorsCommand.NotifyCanExecuteChanged();
            Status = "The saved Windows cursor scheme has been restored.";
        }
        catch (Exception ex) { Status = $"Could not restore Windows cursors: {ex.Message}"; }
    }

    private void ToggleFavorite()
    {
        if (SelectedCursor is null) return;
        SelectedCursor.IsFavorite = !SelectedCursor.IsFavorite;
        if (SelectedCursor.IsFavorite) _favoritePaths.Add(SelectedCursor.Path); else _favoritePaths.Remove(SelectedCursor.Path);
        SaveFavorites();
        var favoriteState = SelectedCursor.IsFavorite;
        RefreshPacks();
        OnPropertyChanged(nameof(FavoriteButtonLabel));
        Status = favoriteState ? $"{SelectedCursor.Name} added to Favorites." : $"{SelectedCursor.Name} removed from Favorites.";
    }

    private void Remove()
    {
        if (SelectedCursor is not { IsBuiltIn: false } cursor) return;
        if (_roleCursorPaths.Values.Any(path => string.Equals(path, cursor.Path, StringComparison.OrdinalIgnoreCase)))
        {
            Status = "This file is assigned as a Windows cursor. Restore the saved Windows cursor scheme before removing it.";
            return;
        }
        if (MessageBox.Show($"Remove {cursor.Name} from the FlowX cursor library and delete its file?", "Remove cursor", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            if (File.Exists(cursor.Path) && IsInsideCursorFolder(cursor.Path)) File.Delete(cursor.Path);
            _allCursors.Remove(cursor);
            _favoritePaths.Remove(cursor.Path);
            foreach (var roleName in _roleCursorPaths.Where(pair => string.Equals(pair.Value, cursor.Path, StringComparison.OrdinalIgnoreCase)).Select(pair => pair.Key).ToArray())
            {
                _roleCursorPaths.Remove(roleName);
                _roleCursors.Remove(roleName);
            }
            SaveFavorites();
            SaveRoleMappings();
            SelectedCursor = _allCursors.FirstOrDefault();
            RefreshPacks();
            Status = $"{cursor.Name} removed from the library.";
        }
        catch (Exception ex) { Status = $"Could not remove {cursor.Name}: {ex.Message}"; }
    }

    private void Reset() { _isUsingSelectedCursor = false; Mouse.OverrideCursor = null; Status = "The normal FlowX pointer is restored."; }

    private void OpenCursorFolder()
    {
        Directory.CreateDirectory(CursorFolder);
        Process.Start(new ProcessStartInfo("explorer.exe", CursorFolder) { UseShellExecute = true });
    }

    private void LoadFavorites()
    {
        try { foreach (var path in JsonSerializer.Deserialize<string[]>(File.ReadAllText(FavoritesPath)) ?? []) _favoritePaths.Add(path); }
        catch { }
    }
    private void SaveFavorites()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(FavoritesPath)!); File.WriteAllText(FavoritesPath, JsonSerializer.Serialize(_favoritePaths)); }
        catch (Exception ex) { Status = $"Could not save favorites: {ex.Message}"; }
    }

    private void LoadRoleMappings()
    {
        try
        {
            var mappings = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(RoleMappingsPath));
            if (mappings is null) return;
            foreach (var mapping in mappings)
            {
                if (!CursorRoles.Any(role => role.RegistryName == mapping.Key) || !File.Exists(mapping.Value)) continue;
                using var stream = File.OpenRead(mapping.Value);
                _roleCursorPaths[mapping.Key] = mapping.Value;
                _roleCursors[mapping.Key] = new Cursor(stream);
            }
        }
        catch { }
    }

    private void SaveRoleMappings()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(RoleMappingsPath)!); File.WriteAllText(RoleMappingsPath, JsonSerializer.Serialize(_roleCursorPaths)); }
        catch (Exception ex) { Status = $"Could not save app cursor roles: {ex.Message}"; }
    }

    public Cursor? GetRoleCursor(DependencyObject? target)
    {
        if (IsCursorPreviewElement(target)) return null;
        while (target is not null)
        {
            var role = target switch
            {
                flowX.Controls.CrosshairCanvas => "Precision Select",
                TextBoxBase or PasswordBox => "Text Select",
                Hyperlink => "Link Select",
                ButtonBase => "Link Select",
                Slider slider => slider.Orientation == Orientation.Horizontal ? "Horizontal Resize" : "Vertical Resize",
                ProgressBar { IsIndeterminate: true } => "Busy",
                FrameworkElement { ToolTip: not null } => "Help Select",
                _ => null
            };
            if (role is not null)
            {
                var selection = CursorRoles.FirstOrDefault(r => r.Label == role);
                if (selection is not null && _roleCursors.TryGetValue(selection.RegistryName, out var cursor)) return cursor;
            }
            target = GetParent(target);
        }
        return _roleCursors.TryGetValue("Arrow", out var normalCursor) ? normalCursor : null;
    }

    public static bool IsCursorPreviewElement(DependencyObject? target)
    {
        while (target is not null)
        {
            if (target is FrameworkElement { Tag: string tag } && tag == "CursorTilePreview") return true;
            target = GetParent(target);
        }
        return false;
    }

    private static DependencyObject? GetParent(DependencyObject item)
    {
        if (item is Visual or System.Windows.Media.Media3D.Visual3D) return VisualTreeHelper.GetParent(item);
        if (item is FrameworkContentElement content) return content.Parent;
        return LogicalTreeHelper.GetParent(item);
    }

    private void SelectCurrentCursorPack()
    {
        var name = SelectedCursor?.PackName;
        if (name is not null) SelectedPack = Packs.FirstOrDefault(pack => pack.Name == name) ?? SelectedPack;
    }

    private void ShowTutorial()
    {
        MessageBox.Show(
            "1. Pick a pack on the left.\n2. Hover a tile to preview; click it to select the cursor.\n3. Use in FlowX applies the selected cursor throughout the app.\n4. Choose a Windows cursor role and select Set as to apply it system-wide. This change affects Windows and other apps.\n5. Restore Windows cursor scheme returns to the scheme saved before FlowX first changed a cursor.\n6. Add or remove Favorites to keep frequently used cursors together.\n7. Import .cur/.ani files or a ZIP pack; each ZIP becomes its own pack.",
            "Cursor Studio tutorial", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private static string GetPackName(string path)
    {
        var relative = Path.GetRelativePath(CursorFolder, path);
        var directory = Path.GetDirectoryName(relative);
        return string.IsNullOrEmpty(directory) || directory == "."
            ? "Imported"
            : directory.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
    }
    private static bool IsCursorExtension(string extension) => extension.Equals(".cur", StringComparison.OrdinalIgnoreCase) || extension.Equals(".ani", StringComparison.OrdinalIgnoreCase);
    private static bool IsInsideCursorFolder(string path) => Path.GetFullPath(path).StartsWith(Path.GetFullPath(CursorFolder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    private static string GetUniqueDirectory(string path) { var candidate = path; var index = 2; while (Directory.Exists(candidate)) candidate = $"{path} ({index++})"; return candidate; }
    private static string GetUniqueFilePath(string path) { if (!File.Exists(path)) return path; var dir = Path.GetDirectoryName(path)!; var name = Path.GetFileNameWithoutExtension(path); var ext = Path.GetExtension(path); var index = 2; string candidate; do { candidate = Path.Combine(dir, $"{name} ({index++}){ext}"); } while (File.Exists(candidate)); return candidate; }
    private static string SanitizeFolderName(string name) { foreach (var invalid in Path.GetInvalidFileNameChars()) name = name.Replace(invalid, '_'); return string.IsNullOrWhiteSpace(name) ? "Cursor Pack" : name; }

    private async void QueueDownloadedCursor(string path)
    {
        if (!IsCursorExtension(Path.GetExtension(path))) return;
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
                    await Application.Current.Dispatcher.InvokeAsync(() =>
                    {
                        if (!_seenDownloads.Add(path)) return;
                        if (AddCursorFile(path, copyIntoLibrary: true)) { RefreshPacks(); Status = $"Added {Path.GetFileNameWithoutExtension(path)} from Downloads."; }
                    });
                    return;
                }
                catch { await Task.Delay(500); }
            }
            await Application.Current.Dispatcher.InvokeAsync(() => Status = $"Could not load {Path.GetFileName(path)}. Check that it is a valid .cur or .ani file.");
        }
        catch (Exception ex) { await Application.Current.Dispatcher.InvokeAsync(() => Status = $"Could not add {Path.GetFileName(path)}: {ex.Message}"); }
    }
}
