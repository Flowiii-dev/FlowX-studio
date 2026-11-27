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
            var view = new WebView2();
            browser.Content = view;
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
                            (target.Scheme != Uri.UriSchemeHttps && target.Scheme != Uri.UriSchemeHttp) ||
                            target.Host.Equals("cursorpacks.com", StringComparison.OrdinalIgnoreCase) ||
                            target.Host.EndsWith(".cursorpacks.com", StringComparison.OrdinalIgnoreCase))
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
