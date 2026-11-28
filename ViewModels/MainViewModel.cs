using System.IO;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Globalization;
using System.Text.Json;
using System.Windows.Threading;
using flowX.Models;
using flowX.Services;

namespace flowX.ViewModels;

public sealed class MainViewModel : ViewModelBase
{
    private readonly PresetService _presetService;
    private readonly OverlayService _overlay;
    private object _currentPage;
    private NavigationItem _selectedNavigation;
    private PresetEntry? _selectedPreset;
    private HotkeyChoice _selectedHotkey;
    private HotkeyChoice _selectedScopeHotkey;
    private string _hotkeyStatus = "Ctrl + Shift + F8 toggles the overlay";
    private readonly DispatcherTimer _crosshairSaveTimer;
    private static string CurrentCrosshairPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "current-crosshair.json");
    private static string HotkeySettingsPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "flowX", "hotkeys.json");

    public MainViewModel(PresetService presetService, OverlayService overlay)
    {
        _presetService = presetService;
        _overlay = overlay;
        CrosshairStudio = new CrosshairStudioViewModel(overlay);
        CursorStudio = new CursorStudioViewModel();
        ScopeStudio = new ScopeStudioViewModel(CrosshairStudio, overlay);
        Settings = new SettingsViewModel();
        Presets = new ObservableCollection<PresetEntry>(_presetService.LoadAll());
        Library = new LibraryViewModel(Presets);
        AddIns = new AddInsViewModel();
        var firstPreset = Presets.FirstOrDefault(p => p.Name.Equals("Default", StringComparison.OrdinalIgnoreCase));
        if (firstPreset is not null)
        {
            _selectedPreset = firstPreset;
            CrosshairStudio.Config.CopyFrom(_presetService.Read(firstPreset));
        }
        RestoreCurrentCrosshair();
        Navigation = new ObservableCollection<NavigationItem>
        {
            new("Crosshair Studio", "⊹", "Crosshair"),
            new("Cursor Studio", "⌖", "Cursor"),
            new("Scope", "◎", "Scope"),
            new("Settings", "⚙", "Settings")
        };
        _selectedNavigation = Navigation[0];
        _currentPage = CrosshairStudio;
        _selectedHotkey = HotkeyChoiceFactory.Create(Key.F8, ModifierKeys.Control | ModifierKeys.Shift);
        _selectedScopeHotkey = HotkeyChoiceFactory.Create(Key.F9, ModifierKeys.Control | ModifierKeys.Shift);
        LoadHotkeys();
        _overlay.StateChanged += (_, _) => { OnPropertyChanged(nameof(OverlayEnabled)); OnPropertyChanged(nameof(ScopeHotkeyStatus)); HotkeyStatus = _overlay.HotkeyStatus; };

        SelectNavigationCommand = new RelayCommand(SelectNavigation);
        OpenLibraryPresetCommand = new RelayCommand(LoadLibraryPreset);
        OpenAddInCommand = new RelayCommand(OpenAddIn);
        ResetCursorCommand = new RelayCommand(_ => _overlay.ResetSafeState());
        ToggleOverlayCommand = new RelayCommand(_ => _overlay.Toggle(), _ => SelectedNavigation.Section != "Scope");
        LoadPresetCommand = new RelayCommand(_ => LoadSelectedPreset(), _ => SelectedPreset is not null);
        SavePresetCommand = new RelayCommand(_ => SaveAsPreset());
        DuplicatePresetCommand = new RelayCommand(_ => SaveAsPreset(SelectedPreset is null ? "Copy" : $"{SelectedPreset.Name} Copy"), _ => SelectedPreset is not null);
        RenamePresetCommand = new RelayCommand(_ => RenameSelectedPreset(), _ => SelectedPreset is { IsBuiltIn: false });
        DeletePresetCommand = new RelayCommand(_ => DeleteSelectedPreset(), _ => SelectedPreset is { IsBuiltIn: false });
        ImportPresetCommand = new RelayCommand(_ => ImportPreset());
        ExportPresetCommand = new RelayCommand(_ => ExportPreset());
        ExportCs2ConfigCommand = new RelayCommand(_ => ExportCs2Config());
        ResetConfigCommand = new RelayCommand(_ => ResetConfig());
        ImportImageCommand = new RelayCommand(_ => ImportImage());
        ClearImageCommand = new RelayCommand(_ => ClearImage());
        _crosshairSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _crosshairSaveTimer.Tick += (_, _) => { _crosshairSaveTimer.Stop(); SaveCurrentCrosshair(); };
        CrosshairStudio.Config.PropertyChanged += (_, _) =>
        {
            _crosshairSaveTimer.Stop();
            _crosshairSaveTimer.Start();
        };
    }

    public ObservableCollection<NavigationItem> Navigation { get; }
    public ObservableCollection<PresetEntry> Presets { get; }
    public LibraryViewModel Library { get; }
    public AddInsViewModel AddIns { get; }
    public CrosshairStudioViewModel CrosshairStudio { get; }
    public CursorStudioViewModel CursorStudio { get; }
    public ScopeStudioViewModel ScopeStudio { get; }
    public SettingsViewModel Settings { get; }
    public object CurrentPage { get => _currentPage; private set => Set(ref _currentPage, value); }
    public NavigationItem SelectedNavigation { get => _selectedNavigation; set { if (Set(ref _selectedNavigation, value)) UpdatePage(); } }
    public PresetEntry? SelectedPreset
    {
        get => _selectedPreset;
        set
        {
            if (Set(ref _selectedPreset, value))
            {
                LoadPresetCommand.NotifyCanExecuteChanged();
                DuplicatePresetCommand.NotifyCanExecuteChanged();
                RenamePresetCommand.NotifyCanExecuteChanged();
                DeletePresetCommand.NotifyCanExecuteChanged();
                if (value is not null) LoadSelectedPreset();
            }
        }
    }
    public HotkeyChoice SelectedHotkey
    {
        get => _selectedHotkey;
        set
        {
            if (value is null || value == _selectedHotkey) return;
            var previous = _selectedHotkey;
            if (!Set(ref _selectedHotkey, value)) return;
            if (ApplyHotkey()) SaveHotkeys();
            else { _selectedHotkey = previous; OnPropertyChanged(nameof(SelectedHotkey)); }
        }
    }
    public HotkeyChoice SelectedScopeHotkey
    {
        get => _selectedScopeHotkey;
        set
        {
            if (value is null || value == _selectedScopeHotkey) return;
            var previous = _selectedScopeHotkey;
            if (!Set(ref _selectedScopeHotkey, value)) return;
            if (ApplyScopeHotkey()) SaveHotkeys();
            else { _selectedScopeHotkey = previous; OnPropertyChanged(nameof(SelectedScopeHotkey)); }
        }
    }
    public string ScopeHotkeyStatus => _overlay.ScopeHotkeyStatus;
    public string HotkeyStatus { get => _hotkeyStatus; private set => Set(ref _hotkeyStatus, value); }
    public bool OverlayEnabled => _overlay.IsEnabled;
    public string Version => "v" + (typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.1.2");
    public string PageTitle => SelectedNavigation.Label;
    public string PageDescription => SelectedNavigation.Section switch
    {
        "Crosshair" => "Dial in your aim with a live, precision crosshair workspace.",
        "Cursor" => "Browse, preview, and assign still or animated cursors across Windows.",
        "Scope" => "Inspect a magnified focus ring with the rest of the scene gently dimmed.",
        "Library" => "Browse your crosshair packs and bring a preset straight into the studio.",
        "AddIns" => "Open the tools that extend your flowX setup.",
        "Settings" => "Choose the FlowX color scheme.",
        _ => "Build a setup that feels right."
    };

    public RelayCommand SelectNavigationCommand { get; }
    public RelayCommand OpenLibraryPresetCommand { get; }
    public RelayCommand OpenAddInCommand { get; }
    public RelayCommand ResetCursorCommand { get; }
    public RelayCommand ToggleOverlayCommand { get; }
    public RelayCommand LoadPresetCommand { get; }
    public RelayCommand SavePresetCommand { get; }
    public RelayCommand DuplicatePresetCommand { get; }
    public RelayCommand RenamePresetCommand { get; }
    public RelayCommand DeletePresetCommand { get; }
    public RelayCommand ImportPresetCommand { get; }
    public RelayCommand ExportPresetCommand { get; }
    public RelayCommand ExportCs2ConfigCommand { get; }
    public RelayCommand ResetConfigCommand { get; }
    public RelayCommand ImportImageCommand { get; }
    public RelayCommand ClearImageCommand { get; }
    public void SetColorScheme(string name) => Settings.SelectedScheme = name;

    public void Initialize(Window window)
    {
        _overlay.Initialize(window, CrosshairStudio.Config, CrosshairStudio, () => { if (SelectedNavigation.Section != "Scope") _overlay.Toggle(); }, _selectedHotkey.Key, _selectedHotkey.Modifiers);
        _overlay.SetScopeHotkey(_selectedScopeHotkey.Key, _selectedScopeHotkey.Modifiers);
        HotkeyStatus = _overlay.HotkeyStatus;
        CrosshairStudio.RefreshOverlayState();
    }

    private void SelectNavigation(object? value)
    {
        if (value is NavigationItem item) SelectedNavigation = item;
    }
    private void LoadLibraryPreset(object? value)
    {
        if (value is not PresetEntry entry) return;
        var match = Presets.FirstOrDefault(p => string.Equals(p.FilePath, entry.FilePath, StringComparison.OrdinalIgnoreCase));
        if (match is null) return;
        var wasSelected = ReferenceEquals(SelectedPreset, match);
        SelectedPreset = match;
        if (wasSelected) LoadSelectedPreset();
        SelectedNavigation = Navigation.First(item => item.Section == "Crosshair");
    }
    private void OpenAddIn(object? value)
    {
        var section = value?.ToString();
        if (section is null) return;
        var target = Navigation.FirstOrDefault(item => string.Equals(item.Section, section, StringComparison.OrdinalIgnoreCase));
        if (target is not null) SelectedNavigation = target;
    }
    private void UpdatePage()
    {
        CrosshairStudio.ScopeMode = SelectedNavigation.Section == "Scope";
        if (SelectedNavigation.Section == "Scope" && _overlay.IsEnabled) _overlay.Toggle();
        ToggleOverlayCommand.NotifyCanExecuteChanged();
        CurrentPage = SelectedNavigation.Section switch
        {
            "Crosshair" => CrosshairStudio,
            "Scope" => ScopeStudio,
            "Settings" => Settings,
            "Cursor" => CursorStudio,
            "Library" => Library,
            "AddIns" => AddIns,
            _ => new PlaceholderViewModel(SelectedNavigation.Section, PageDescription)
        };
        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(PageDescription));
    }
    private bool ApplyHotkey()
    {
        if (_selectedHotkey is null) return false;
        var success = _overlay.SetHotkey(_selectedHotkey.Key, _selectedHotkey.Modifiers);
        HotkeyStatus = _overlay.HotkeyStatus;
        return success;
    }
    private bool ApplyScopeHotkey()
    {
        if (_selectedScopeHotkey is null) return false;
        var success = _overlay.SetScopeHotkey(_selectedScopeHotkey.Key, _selectedScopeHotkey.Modifiers);
        OnPropertyChanged(nameof(ScopeHotkeyStatus));
        return success;
    }
    private void LoadSelectedPreset()
    {
        if (SelectedPreset is null) return;
        try
        {
            CrosshairStudio.Config.CopyFrom(_presetService.Read(SelectedPreset));
            if (CrosshairStudio.ScopeMode) CrosshairStudio.Config.ScopeEnabled = true;
        }
        catch (Exception ex) { MessageBox.Show($"Could not load this preset.\n\n{ex.Message}", "Preset error", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void SaveAsPreset(string? suggestedName = null)
    {
        var name = Microsoft.VisualBasic.Interaction.InputBox("Give this crosshair a name.", "Save preset", suggestedName ?? CrosshairStudio.Config.Name + " Custom");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var entry = _presetService.SaveUserPreset(CrosshairStudio.Config, name);
            RefreshPresets(entry);
            SelectedPreset = entry;
        }
        catch (Exception ex) { MessageBox.Show($"Could not save the preset.\n\n{ex.Message}", "Preset error", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void RenameSelectedPreset()
    {
        if (SelectedPreset is not { IsBuiltIn: false } selected) return;
        var name = Microsoft.VisualBasic.Interaction.InputBox("Choose a new name for this preset.", "Rename preset", selected.Name);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var path = _presetService.Rename(selected, name, CrosshairStudio.Config);
            CrosshairStudio.Config.Name = name;
            var entry = new PresetEntry { Name = name, Description = CrosshairStudio.Config.Description, FilePath = path, IsBuiltIn = false };
            RefreshPresets(entry); SelectedPreset = entry;
        }
        catch (Exception ex) { MessageBox.Show($"Could not rename the preset.\n\n{ex.Message}", "Preset error", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void DeleteSelectedPreset()
    {
        if (SelectedPreset is not { IsBuiltIn: false } selected) return;
        if (MessageBox.Show($"Delete “{selected.Name}” from your presets?", "Delete preset", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { _presetService.Delete(selected); RefreshPresets(Presets.FirstOrDefault(x => x.Name == "Default")); }
        catch (Exception ex) { MessageBox.Show($"Could not delete the preset.\n\n{ex.Message}", "Preset error", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void ImportPreset()
    {
        var dialog = new Microsoft.Win32.OpenFileDialog { Title = "Import a crosshair preset", Filter = "JSON preset|*.json", CheckFileExists = true };
        if (dialog.ShowDialog() != true) return;
        try { var entry = _presetService.Import(dialog.FileName); RefreshPresets(entry); SelectedPreset = entry; }
        catch (Exception ex) { MessageBox.Show($"That file could not be imported as a preset.\n\n{ex.Message}", "Import failed", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void ExportPreset()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog { Title = "Export crosshair preset", Filter = "JSON preset|*.json", FileName = CrosshairStudio.Config.Name + ".json", DefaultExt = ".json" };
        if (dialog.ShowDialog() != true) return;
        try { _presetService.Export(CrosshairStudio.Config, dialog.FileName); }
        catch (Exception ex) { MessageBox.Show($"The preset could not be exported.\n\n{ex.Message}", "Export failed", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void ResetConfig()
    {
        var defaultPreset = Presets.FirstOrDefault(p => p.Name.Equals("Default", StringComparison.OrdinalIgnoreCase));
        if (defaultPreset is not null) { CrosshairStudio.Config.CopyFrom(_presetService.Read(defaultPreset)); SelectedPreset = defaultPreset; }
        else CrosshairStudio.Config.CopyFrom(new CrosshairConfig());
    }

    private void RestoreCurrentCrosshair()
    {
        try
        {
            if (!File.Exists(CurrentCrosshairPath)) return;
            var saved = JsonSerializer.Deserialize<CrosshairConfig>(File.ReadAllText(CurrentCrosshairPath));
            if (saved is null) return;
            if (saved.ImageMode && (string.IsNullOrWhiteSpace(saved.ImagePath) || !File.Exists(saved.ImagePath)))
            {
                saved.ImageMode = false;
                saved.ImagePath = null;
            }
            CrosshairStudio.Config.CopyFrom(saved);
        }
        catch { }
    }

    private void SaveCurrentCrosshair()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CurrentCrosshairPath)!);
            File.WriteAllText(CurrentCrosshairPath, JsonSerializer.Serialize(CrosshairStudio.Config));
        }
        catch { }
    }
    public void SaveState()
    {
        _crosshairSaveTimer.Stop();
        SaveCurrentCrosshair();
        CrosshairStudio.SaveScopeSettingsNow();
        SaveHotkeys();
    }

    private void LoadHotkeys()
    {
        try
        {
            if (!File.Exists(HotkeySettingsPath)) return;
            var saved = JsonSerializer.Deserialize<SavedHotkeys>(File.ReadAllText(HotkeySettingsPath));
            if (saved is null) return;
            if (Enum.IsDefined(saved.CrosshairKey) && saved.CrosshairKey != Key.None)
                _selectedHotkey = HotkeyChoiceFactory.Create(saved.CrosshairKey, saved.CrosshairModifiers);
            if (Enum.IsDefined(saved.ScopeToggleKey) && saved.ScopeToggleKey != Key.None)
                _selectedScopeHotkey = HotkeyChoiceFactory.Create(saved.ScopeToggleKey, saved.ScopeToggleModifiers);
        }
        catch { }
    }

    private void SaveHotkeys()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HotkeySettingsPath)!);
            File.WriteAllText(HotkeySettingsPath, JsonSerializer.Serialize(new SavedHotkeys
            {
                CrosshairKey = _selectedHotkey.Key,
                CrosshairModifiers = _selectedHotkey.Modifiers,
                ScopeToggleKey = _selectedScopeHotkey.Key,
                ScopeToggleModifiers = _selectedScopeHotkey.Modifiers
            }));
        }
        catch { }
    }

    private sealed class SavedHotkeys
    {
        public Key CrosshairKey { get; set; } = Key.F8;
        public ModifierKeys CrosshairModifiers { get; set; } = ModifierKeys.Control | ModifierKeys.Shift;
        public Key ScopeToggleKey { get; set; } = Key.F9;
        public ModifierKeys ScopeToggleModifiers { get; set; } = ModifierKeys.Control | ModifierKeys.Shift;
    }

    private void ExportCs2Config()
    {
        var config = CrosshairStudio.Config;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export native CS2 crosshair config",
            Filter = "Counter-Strike 2 config|*.cfg|All files|*.*",
            FileName = "flowx-crosshair.cfg",
            DefaultExt = ".cfg"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var color = (Color)ColorConverter.ConvertFromString(config.Color);
            static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
            var commands = new[]
            {
                "// FlowX Studio · native Counter-Strike 2 crosshair",
                "cl_crosshairstyle 4",
                $"cl_crosshairsize {Number(config.LineLength)}",
                $"cl_crosshairthickness {Number(config.Thickness)}",
                $"cl_crosshairgap {Number(config.CenterGap)}",
                $"cl_crosshair_t {(config.TStyle ? 1 : 0)}",
                $"cl_crosshairdot {(config.CenterDotEnabled ? 1 : 0)}",
                $"cl_crosshair_drawoutline {(config.OutlineThickness > 0 ? 1 : 0)}",
                $"cl_crosshair_outlinethickness {Number(config.OutlineThickness)}",
                "cl_crosshairusealpha 1",
                $"cl_crosshairalpha {(int)Math.Round(config.Opacity * 255)}",
                "cl_crosshaircolor 5",
                $"cl_crosshaircolor_r {color.R}",
                $"cl_crosshaircolor_g {color.G}",
                $"cl_crosshaircolor_b {color.B}"
            };
            File.WriteAllLines(dialog.FileName, commands);
            var note = config.Rotation != 0 || config.ImageMode || config.ScopeEnabled
                ? "\n\nCS2's native crosshair does not include the FlowX rotation, custom image, or scope ring; those parts remain FlowX-only."
                : string.Empty;
            MessageBox.Show($"Saved the native CS2 crosshair config. In CS2, open the developer console and run: exec {Path.GetFileNameWithoutExtension(dialog.FileName)}\n\nThe overlay stays a separate FlowX window and is not written into the game.{note}", "CS2 crosshair exported", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { MessageBox.Show($"Could not export the CS2 config: {ex.Message}", "Export failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }
    private void ImportImage()
    {
        var path = ImageImportService.PickImage();
        if (path is null) return;
        try { _ = ImageImportService.Load(path); CrosshairStudio.Config.ImagePath = path; CrosshairStudio.Config.ImageMode = true; CrosshairStudio.ImageStatus = Path.GetFileName(path); }
        catch (Exception ex) { MessageBox.Show($"This image could not be opened.\n\n{ex.Message}", "Image import failed", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
    private void ClearImage() { CrosshairStudio.Config.ImagePath = null; CrosshairStudio.Config.ImageMode = false; CrosshairStudio.ImageStatus = "No image loaded"; }
    private void RefreshPresets(PresetEntry? select)
    {
        Presets.Clear();
        foreach (var entry in _presetService.LoadAll()) Presets.Add(entry);
        SelectedPreset = select is null ? null : Presets.FirstOrDefault(p => string.Equals(p.FilePath, select.FilePath, StringComparison.OrdinalIgnoreCase));
    }
}






