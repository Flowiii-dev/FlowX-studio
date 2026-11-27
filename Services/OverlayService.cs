using System.Windows;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using flowX.Models;
using flowX.Overlays;
using flowX.ViewModels;

namespace flowX.Services;

public sealed class OverlayService : IDisposable
{
    private CrosshairOverlayWindow? _window;
    private readonly HotkeyService _hotkey = new();
    private readonly HotkeyService _scopeHotkey = new(0x5A32);
    private CrosshairConfig? _config;
    private ScopeOverlayWindow? _scopeWindow;
    private bool _isEnabled;

    public bool IsEnabled => _isEnabled;
    public string HotkeyStatus => _hotkey.Status;
    public event EventHandler? StateChanged;

    public string ScopeHotkeyStatus => _scopeHotkey.Status;
    public bool ScopePinned => _scopeWindow?.IsPinned ?? false;
    public bool ScopeRightButtonEnabled => _scopeWindow?.RightButtonEnabled ?? true;
    public bool ToggleScopeRightButton() { if (_scopeWindow is null) return false; _scopeWindow.RightButtonEnabled = !_scopeWindow.RightButtonEnabled; StateChanged?.Invoke(this, EventArgs.Empty); return _scopeWindow.RightButtonEnabled; }

    public void Initialize(Window host, CrosshairConfig config, CrosshairStudioViewModel scopeSettings, Action toggleOverlay, Key key, ModifierKeys modifiers)
    {
        _config = config;
        _window = new CrosshairOverlayWindow(config);
        _hotkey.Initialize(host, toggleOverlay, key, modifiers);
        _scopeWindow = new ScopeOverlayWindow(scopeSettings);
        _scopeWindow.BecameVisible += RaiseCrosshairAboveScope;
        _scopeHotkey.Initialize(host, ToggleScope, Key.F9, ModifierKeys.Control | ModifierKeys.Shift);
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool SetScopeHotkey(Key key, ModifierKeys modifiers)
    {
        var success = _scopeHotkey.Change(key, modifiers);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return success;
    }

    public void ToggleScope() => TogglePinnedScope();
    public bool TogglePinnedScope() { var value = _scopeWindow?.TogglePinned() ?? false; StateChanged?.Invoke(this, EventArgs.Empty); return value; }

    public bool SetHotkey(Key key, ModifierKeys modifiers)
    {
        var success = _hotkey.Change(key, modifiers);
        StateChanged?.Invoke(this, EventArgs.Empty);
        return success;
    }

    public void Toggle()
    {
        if (_isEnabled) Disable(); else Enable();
    }

    public void Enable()
    {
        if (_window is null) return;
        _window.Show();
        _isEnabled = true;
        RaiseCrosshairAboveScope();
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Disable()
    {
        _window?.Hide();
        _isEnabled = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ResetSafeState()
    {
        Disable();
        Mouse.OverrideCursor = null;
        if (Application.Current?.MainWindow is { } main) main.Cursor = Cursors.Arrow;
    }

    private void RaiseCrosshairAboveScope()
    {
        if (_window?.IsVisible != true) return;
        var handle = new WindowInteropHelper(_window).Handle;
        SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
    }

    public void Dispose()
    {
        _hotkey.Dispose();
        _scopeHotkey.Dispose();
        _window?.Close();
        _scopeWindow?.Close();
        _window = null;
        _scopeWindow = null;
        _isEnabled = false;
    }

    private const uint SwpNoSize = 0x0001, SwpNoMove = 0x0002, SwpNoActivate = 0x0010;
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
}
