using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace flowX.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly ContextMenu _menu;
    private static Drawing.Bitmap? _whiteLogoSource;
    public bool Visible { get => _icon.Visible; set => _icon.Visible = value; }
    public TrayService(Action open, Action toggleCrosshair, Action toggleScope, Action toggleRightClickScope, Action resetCursor, Action<string> setTheme, Action quit)
    {
        _menu = new ContextMenu
        {
            Placement = PlacementMode.MousePoint,
            Background = Application.Current.TryFindResource("PanelBrush") as Brush,
            BorderBrush = Application.Current.TryFindResource("BorderBrush") as Brush
        };
        AddMenuItem(_menu, "Open FlowX", open);
        AddMenuItem(_menu, "Toggle crosshair overlay", toggleCrosshair);
        AddMenuItem(_menu, "Toggle pinned Scope", toggleScope);
        AddMenuItem(_menu, "Toggle right-button Scope activation", toggleRightClickScope);
        AddMenuItem(_menu, "Restore normal cursor", resetCursor);
        var themes = new MenuItem { Header = "Color scheme" };
        foreach (var theme in new[] { "Ember", "Ocean", "Violet", "Emerald" })
            AddMenuItem(themes, theme, () => setTheme(theme));
        _menu.Items.Add(themes);
        _menu.Items.Add(new Separator());
        AddMenuItem(_menu, "Quit FlowX", quit);

        _icon = new Forms.NotifyIcon { Icon = CreateFlowXIcon("Ember", "#FFFF7A1A"), Text = "FlowX", Visible = true };
        _icon.MouseUp += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Right)
                Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(ShowMenu));
            else if (e.Button == Forms.MouseButtons.Left)
                open();
        };
    }

    private static void AddMenuItem(ItemsControl parent, string label, Action action)
    {
        var item = new MenuItem { Header = label, Padding = new Thickness(12, 7, 18, 7) };
        item.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        item.SetResourceReference(Control.BackgroundProperty, "PanelBrush");
        item.Click += (_, _) => action();
        parent.Items.Add(item);
    }

    private void ShowMenu()
    {
        _menu.PlacementTarget = Application.Current.MainWindow;
        _menu.IsOpen = true;
    }

    public void SetTheme(string theme, string customAccentColor)
    {
        try
        {
            var next = CreateFlowXIcon(theme, customAccentColor);
            var old = _icon.Icon; _icon.Icon = next; old?.Dispose();
        }
        catch
        {
            // Keep the last working tray icon if custom tinting is unavailable on this system.
        }
    }
    private static Drawing.Icon CreateFlowXIcon(string theme, string customAccentColor)
    {
        if (theme == "Custom")
        {
            _whiteLogoSource ??= new Drawing.Bitmap(Path.Combine(AppContext.BaseDirectory, "Resources", "Logos", "Icon-White.jpg"));
            using var bitmap = new Drawing.Bitmap(32, 32);
            using (var graphics = Drawing.Graphics.FromImage(bitmap)) graphics.DrawImage(_whiteLogoSource, 0, 0, 32, 32);
            for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++)
            {
                var c = bitmap.GetPixel(x, y); var lum = (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;
                var tint = Drawing.ColorTranslator.FromHtml(customAccentColor.Length == 9 ? "#" + customAccentColor[3..] : customAccentColor);
                if (lum > 0.1) { var brightness = Math.Clamp(lum * 1.2, 0, 1); bitmap.SetPixel(x, y, Drawing.Color.FromArgb(c.A, (int)(tint.R * brightness), (int)(tint.G * brightness), (int)(tint.B * brightness))); }
            }
            var handle = bitmap.GetHicon();
            try { using var icon = Drawing.Icon.FromHandle(handle); return (Drawing.Icon)icon.Clone(); }
            finally { DestroyIcon(handle); }
        }
        var path = Path.Combine(AppContext.BaseDirectory, "Resources", "Logos", $"Icon-{theme}.ico");
        return new Drawing.Icon(File.Exists(path) ? path : Path.Combine(AppContext.BaseDirectory, "Resources", "Logos", "Icon-Ember.ico"));
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr handle);
    public void Dispose() { _menu.IsOpen = false; _icon.Visible = false; _icon.Dispose(); _whiteLogoSource?.Dispose(); _whiteLogoSource = null; }
}
