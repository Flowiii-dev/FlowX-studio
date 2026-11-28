using System.Windows;
using flowX.Services;
using flowX.ViewModels;
using System.Windows.Media.Imaging;
using System.IO;
using System.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace flowX;

public partial class App : Application
{
    private OverlayService? _overlayService;
    private TrayService? _trayService;
    private Mutex? _singleInstanceMutex;
    private bool _ownsSingleInstanceMutex;
    private const int WmActivateExistingInstance = 0x8000 + 0x4F1;
    private const string SingleInstanceMutexName = "Local\\FlowXStudio.SingleInstance.7A42C9F1";
    public static bool IsExiting { get; set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out _ownsSingleInstanceMutex);
        if (!_ownsSingleInstanceMutex)
        {
            ActivateExistingInstance();
            Shutdown();
            return;
        }
        var presetService = new PresetService();
        _overlayService = new OverlayService();
        var window = new MainWindow
        {
            DataContext = new MainViewModel(presetService, _overlayService)
        };
        MainWindow = window;
        RegisterActivationMessage(window);
        var vm = (MainViewModel)window.DataContext;
        window.Icon = vm.Settings.TaskbarIconSource;
        SettingsViewModel.ThemeChanged += theme => window.Dispatcher.Invoke(() => { window.Icon = vm.Settings.TaskbarIconSource; _trayService?.SetTheme(theme, vm.Settings.CustomAccentColor); });
        SettingsViewModel.TrayEnabledChanged += enabled => window.Dispatcher.Invoke(() => { if (_trayService is not null) _trayService.Visible = enabled; });
        try
        {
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
        }
        catch
        {
            // Tray integration is optional; do not prevent the main window from opening.
            _trayService?.Dispose();
            _trayService = null;
        }
        window.Show();
        _ = new UpdateService().CheckAndOfferAsync(window);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (MainWindow?.DataContext is MainViewModel vm) vm.SaveState();
        _overlayService?.Dispose();
        _trayService?.Dispose();
        IsExiting = true;
        if (_ownsSingleInstanceMutex)
        {
            _singleInstanceMutex?.ReleaseMutex();
            _ownsSingleInstanceMutex = false;
        }
        _singleInstanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static void RegisterActivationMessage(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            var source = HwndSource.FromHwnd(new WindowInteropHelper(window).Handle);
            source?.AddHook((IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if (message != WmActivateExistingInstance) return IntPtr.Zero;
                window.Dispatcher.BeginInvoke(() =>
                {
                    if (!window.IsVisible) window.Show();
                    if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
                    window.Activate();
                    window.Topmost = true;
                    window.Topmost = false;
                });
                handled = true;
                return IntPtr.Zero;
            });
        };
    }

    private static void ActivateExistingInstance()
    {
        var handle = FindWindow(null, "FlowX");
        if (handle != IntPtr.Zero) PostMessage(handle, WmActivateExistingInstance, IntPtr.Zero, IntPtr.Zero);
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
}
