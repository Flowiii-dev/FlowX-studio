using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace flowX.Services;

public sealed class HotkeyService : IDisposable
{
    private readonly int _hotkeyId;
    private const int WmHotkey = 0x0312;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModAlt = 0x0001;
    private HwndSource? _source;
    private IntPtr _handle;
    private Action? _onPressed;
    private bool _registered;

    public HotkeyService(int hotkeyId = 0x5A31) => _hotkeyId = hotkeyId;

    public string Status { get; private set; } = "Not configured";

    public bool Initialize(Window host, Action onPressed, Key key, ModifierKeys modifiers)
    {
        _onPressed = onPressed;
        _handle = new WindowInteropHelper(host).EnsureHandle();
        _source = HwndSource.FromHwnd(_handle);
        _source?.AddHook(WindowProc);
        return Change(key, modifiers);
    }

    public bool Change(Key key, ModifierKeys modifiers)
    {
        Unregister();
        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) { Status = "Choose a supported function key."; return false; }
        uint flags = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) flags |= ModControl;
        if (modifiers.HasFlag(ModifierKeys.Shift)) flags |= ModShift;
        if (modifiers.HasFlag(ModifierKeys.Alt)) flags |= ModAlt;
        _registered = RegisterHotKey(_handle, _hotkeyId, flags, (uint)vk);
        Status = _registered ? $"{FormatModifiers(modifiers)}{key} toggles the overlay" : $"{FormatModifiers(modifiers)}{key} is already in use";
        return _registered;
    }

    private IntPtr WindowProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == WmHotkey && wParam.ToInt32() == _hotkeyId)
        {
            _onPressed?.Invoke();
            handled = true;
        }
        return IntPtr.Zero;
    }

    private void Unregister()
    {
        if (_registered) UnregisterHotKey(_handle, _hotkeyId);
        _registered = false;
    }

    private static string FormatModifiers(ModifierKeys modifiers) =>
        (modifiers.HasFlag(ModifierKeys.Control) ? "Ctrl + " : "") +
        (modifiers.HasFlag(ModifierKeys.Shift) ? "Shift + " : "") +
        (modifiers.HasFlag(ModifierKeys.Alt) ? "Alt + " : "");

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WindowProc);
        _source = null;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
