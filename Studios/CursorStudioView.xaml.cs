using System.Windows;
using System.Windows.Controls;
using Microsoft.Web.WebView2.Wpf;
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
            var view = new WebView2 { Source = new Uri(url) };
            browser.Content = view;
            browser.Loaded += async (_, _) =>
            {
                try
                {
                    await view.EnsureCoreWebView2Async();
                    view.CoreWebView2.DownloadStarting += (_, args) =>
                    {
                        var downloads = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                        Directory.CreateDirectory(downloads);
                        args.ResultFilePath = System.IO.Path.Combine(downloads, System.IO.Path.GetFileName(args.ResultFilePath));
                    };
                }
                catch (Exception ex) { MessageBox.Show(browser, $"The in-app browser could not start. Install the Microsoft Edge WebView2 Runtime and try again.\n\n{ex.Message}", "Browser unavailable", MessageBoxButton.OK, MessageBoxImage.Warning); }
            };
            browser.Show();
        }
    }
}
