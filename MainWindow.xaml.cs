using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using flowX.ViewModels;

namespace flowX;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => (DataContext as MainViewModel)?.Initialize(this);
        PreviewMouseMove += (_, e) =>
        {
            if (DataContext is not MainViewModel vm) return;
            if (CursorStudioViewModel.IsCursorPreviewElement(e.OriginalSource as DependencyObject))
            {
                Mouse.OverrideCursor = null;
                return;
            }
            Mouse.OverrideCursor = vm.CursorStudio.GetRoleCursor(e.OriginalSource as DependencyObject)
                ?? (vm.CursorStudio.IsUsingSelectedCursor ? vm.CursorStudio.SelectedCursor?.Cursor : null);
        };
        MouseLeave += (_, _) => Mouse.OverrideCursor = null;
        StateChanged += (_, _) => MaximizeButton.Content = WindowState == WindowState.Maximized ? "❐" : "□";
        Closing += (_, e) => { if (!App.IsExiting && (DataContext as MainViewModel)?.Settings.TrayEnabled == true) { e.Cancel = true; Hide(); } else App.IsExiting = true; };
    }
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (LogoMenuButton.IsMouseOver || MinimizeButton.IsMouseOver || MaximizeButton.IsMouseOver) return;
        if (e.ChangedButton != MouseButton.Left) return;
        if (e.ClickCount == 2) ToggleMaximize();
        else if (WindowState != WindowState.Maximized) DragMove();
    }
    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) => ToggleMaximize();
    private void Close_Click(object sender, RoutedEventArgs e) => Close();
    private void Logo_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        var settings = new MenuItem { Header = "Settings" };
        settings.Click += (_, _) => { if (DataContext is MainViewModel vm) vm.SelectedNavigation = vm.Navigation.First(n => n.Section == "Settings"); };
        var tray = new MenuItem { Header = "Show icon in system tray", IsCheckable = true, IsChecked = (DataContext as MainViewModel)?.Settings.TrayEnabled == true };
        tray.Click += (_, _) => { if (DataContext is MainViewModel vm) vm.Settings.TrayEnabled = tray.IsChecked; };
        var quit = new MenuItem { Header = "Quit FlowX" };
        quit.Click += (_, _) => { App.IsExiting = true; Application.Current.Shutdown(); };
        menu.Items.Add(settings); menu.Items.Add(tray); menu.Items.Add(new Separator()); menu.Items.Add(quit);
        menu.PlacementTarget = (UIElement)sender; menu.IsOpen = true;
    }
    private void ToggleMaximize() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
}
