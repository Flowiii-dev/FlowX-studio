using System.Windows;
using flowX.Services;
using flowX.ViewModels;
using System.Windows.Media.Imaging;
using System.IO;

namespace flowX;

public partial class App : Application
{
    private OverlayService? _overlayService;
    private TrayService? _trayService;
    public static bool IsExiting { get; set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var presetService = new PresetService();
        _overlayService = new OverlayService();
        var window = new MainWindow
        {
            DataContext = new MainViewModel(presetService, _overlayService)
        };
        MainWindow = window;
        var vm = (MainViewModel)window.DataContext;
        window.Icon = vm.Settings.TaskbarIconSource;
        SettingsViewModel.ThemeChanged += theme => window.Dispatcher.Invoke(() => { window.Icon = vm.Settings.TaskbarIconSource; _trayService?.SetTheme(theme, vm.Settings.CustomAccentColor); });
        SettingsViewModel.TrayEnabledChanged += enabled => window.Dispatcher.Invoke(() => { if (_trayService is not null) _trayService.Visible = enabled; });
        _trayService = new TrayService(
            () => window.Dispatcher.Invoke(() => { window.Show(); window.WindowState = WindowState.Normal; window.Activate(); }),
            () => window.Dispatcher.Invoke(() => _overlayService?.Toggle()),
            () => window.Dispatcher.Invoke(() => _overlayService?.TogglePinnedScope()),
            () => window.Dispatcher.Invoke(() => _overlayService?.ToggleScopeRightButton()),
            () => window.Dispatcher.Invoke(() => vm.ResetCursorCommand.Execute(null)),
            theme => window.Dispatcher.Invoke(() => vm.SetColorScheme(theme)),
            () => window.Dispatcher.Invoke(() => { IsExiting = true; Shutdown(); }));
        _trayService.SetTheme(vm.Settings.SelectedScheme, vm.Settings.CustomAccentColor);
        _trayService.Visible = vm.Settings.TrayEnabled;
        window.Show();
        _ = new UpdateService().CheckAndOfferAsync(window);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _overlayService?.Dispose();
        _trayService?.Dispose();
        IsExiting = true;
        base.OnExit(e);
    }
}
