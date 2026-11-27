using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
using Microsoft.Web.WebView2.Core;
using System.IO;

namespace flowX.Studios;

public partial class CursorStudioView : UserControl
{
    public CursorStudioView() => InitializeComponent();

    private void Library_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string url })
        {
            var browser = new Window { Title = new Uri(url).Host + " · FlowX", Width = 1050, Height = 760, Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner };
            var host = new DockPanel();
            var notice = new Border
            {
                Background = System.Windows.Media.Brushes.DarkGoldenrod,
                Padding = new Thickness(12, 8, 12, 8),
                Child = new TextBlock
                {
                    Text = "Security note: FlowX blocks website permission requests. If a page says to press Allow to verify, do not do it; the site may be showing an anti-bot check.",
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = System.Windows.Media.Brushes.White,
                    FontSize = 12
                }
            };
            DockPanel.SetDock(notice, Dock.Top);
            host.Children.Add(notice);
            var view = new WebView2();
            host.Children.Add(view);
            browser.Content = host;
            browser.Loaded += async (_, _) =>
            {
                try
                {
                    await view.EnsureCoreWebView2Async();
                    var core = view.CoreWebView2;
                    core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
                    core.NewWindowRequested += (_, args) =>
                    {
                        args.Handled = true;
                        if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var popupUri) &&
                            (popupUri.Scheme == Uri.UriSchemeHttps || popupUri.Scheme == Uri.UriSchemeHttp))
                            core.Navigate(popupUri.ToString());
                    };
                    core.NavigationStarting += (_, args) =>
                    {
                        if (!Uri.TryCreate(args.Uri, UriKind.Absolute, out var target) ||
                            (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp))
                            args.Cancel = true;
                    };
                    core.DownloadStarting += (_, args) =>
                    {
                        var downloads = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                        Directory.CreateDirectory(downloads);
                        args.ResultFilePath = System.IO.Path.Combine(downloads, System.IO.Path.GetFileName(args.ResultFilePath));
                    };
                    core.Navigate(url);
                }
                catch (Exception ex) { MessageBox.Show(browser, $"The in-app browser could not start. Install the Microsoft Edge WebView2 Runtime and try again.\n\n{ex.Message}", "Browser unavailable", MessageBoxButton.OK, MessageBoxImage.Warning); }
            };
            browser.Show();
        }
    }
}
