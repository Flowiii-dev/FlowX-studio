using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using System.Windows;

namespace flowX.Services;

public sealed class TrayService : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private static Drawing.Bitmap? _whiteLogoSource;
    public bool Visible { get => _icon.Visible; set => _icon.Visible = value; }
    public TrayService(Action open, Action toggleCrosshair, Action toggleScope, Action toggleRightClickScope, Action resetCursor, Action<string> setTheme, Action quit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open FlowX", null, (_, _) => open());
        menu.Items.Add("Toggle crosshair overlay", null, (_, _) => toggleCrosshair());
        menu.Items.Add("Toggle pinned Scope", null, (_, _) => toggleScope());
        menu.Items.Add("Toggle right-button Scope activation", null, (_, _) => toggleRightClickScope());
        menu.Items.Add("Restore normal cursor", null, (_, _) => resetCursor());
        var themes = new Forms.ToolStripMenuItem("Color scheme");
        foreach (var theme in new[] { "Ember", "Ocean", "Violet", "Emerald" })
            themes.DropDownItems.Add(theme, null, (_, _) => setTheme(theme));
        menu.Items.Add(themes);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("Quit FlowX", null, (_, _) => quit());
        _icon = new Forms.NotifyIcon { Icon = CreateFlowXIcon("Ember", "#FFFF7A1A"), Text = "FlowX", ContextMenuStrip = menu, Visible = true };
        _icon.DoubleClick += (_, _) => open();
    }
    public void SetTheme(string theme, string customAccentColor)
    {
        var next = CreateFlowXIcon(theme, customAccentColor);
        var old = _icon.Icon; _icon.Icon = next; old?.Dispose();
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
    public void Dispose() { _icon.Visible = false; _icon.Dispose(); _whiteLogoSource?.Dispose(); _whiteLogoSource = null; }
}
