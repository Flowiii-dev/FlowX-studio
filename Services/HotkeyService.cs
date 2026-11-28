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
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;
    private HwndSource? _source;
    private IntPtr _handle;
    private Action? _onPressed;
    private bool _registered;
    private bool _hasCurrentBinding;
    private Key _currentKey;
    private ModifierKeys _currentModifiers;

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
        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) { Status = "Choose a supported key."; return false; }
        if (!modifiers.HasFlag(ModifierKeys.Control) && !modifiers.HasFlag(ModifierKeys.Alt) && !modifiers.HasFlag(ModifierKeys.Windows))
        {
            Status = "Add Ctrl, Alt, or Win to keep ordinary typing unaffected.";
            return false;
        }
        if (_registered && _currentKey == key && _currentModifiers == modifiers)
        {
            Status = $"{FormatModifiers(modifiers)}{key} toggles the overlay";
            return true;
        }

        var hadPrevious = _registered && _hasCurrentBinding;
        var previousKey = _currentKey;
        var previousModifiers = _currentModifiers;
        Unregister();
        if (TryRegister(key, modifiers))
        {
            _currentKey = key;
            _currentModifiers = modifiers;
            _hasCurrentBinding = true;
            _registered = true;
            Status = $"{FormatModifiers(modifiers)}{key} toggles the overlay";
            return true;
        }

        var requested = $"{FormatModifiers(modifiers)}{key}";
        if (hadPrevious && TryRegister(previousKey, previousModifiers))
        {
            _currentKey = previousKey;
            _currentModifiers = previousModifiers;
            _hasCurrentBinding = true;
            _registered = true;
            Status = $"{requested} is unavailable; {FormatModifiers(previousModifiers)}{previousKey} remains active";
        }
        else
        {
            _hasCurrentBinding = false;
            _registered = false;
            Status = $"{requested} is unavailable";
        }
        return false;
    }

    private bool TryRegister(Key key, ModifierKeys modifiers)
    {
        var vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) return false;
        uint flags = 0;
        if (modifiers.HasFlag(ModifierKeys.Control)) flags |= ModControl;
        if (modifiers.HasFlag(ModifierKeys.Shift)) flags |= ModShift;
        if (modifiers.HasFlag(ModifierKeys.Alt)) flags |= ModAlt;
        if (modifiers.HasFlag(ModifierKeys.Windows)) flags |= ModWin;
        return RegisterHotKey(_handle, _hotkeyId, flags | ModNoRepeat, (uint)vk);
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
        (modifiers.HasFlag(ModifierKeys.Alt) ? "Alt + " : "") +
        (modifiers.HasFlag(ModifierKeys.Windows) ? "Win + " : "");

    public void Dispose()
    {
        Unregister();
        _source?.RemoveHook(WindowProc);
        _source = null;
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
