using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using flowX.Models;

namespace flowX.Controls;

public partial class HotkeyCaptureControl : UserControl
{
    private bool _listening;

    public static readonly DependencyProperty SelectedHotkeyProperty = DependencyProperty.Register(
        nameof(SelectedHotkey), typeof(HotkeyChoice), typeof(HotkeyCaptureControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedHotkeyChanged));

    public HotkeyCaptureControl() => InitializeComponent();

    public HotkeyChoice? SelectedHotkey
    {
        get => (HotkeyChoice?)GetValue(SelectedHotkeyProperty);
        set => SetValue(SelectedHotkeyProperty, value);
    }

    public bool RequireSystemModifier { get; set; } = true;

    private static void OnSelectedHotkeyChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((HotkeyCaptureControl)sender).UpdateLabel();

    private void OnCaptureClick(object sender, RoutedEventArgs e)
    {
        _listening = true;
        CaptureLabel.Text = "Press a shortcut…";
        CaptureButton.Focus();
        Keyboard.Focus(CaptureButton);
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_listening) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Escape)
        {
            _listening = false;
            UpdateLabel();
            e.Handled = true;
            return;
        }
        if (!RequireSystemModifier && key is Key.Delete or Key.Back)
        {
            SelectedHotkey = HotkeyChoiceFactory.Create(Key.None, ModifierKeys.None);
            _listening = false;
            UpdateLabel();
            e.Handled = true;
            return;
        }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        var modifiers = Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows);
        if (RequireSystemModifier && !modifiers.HasFlag(ModifierKeys.Control) && !modifiers.HasFlag(ModifierKeys.Alt) && !modifiers.HasFlag(ModifierKeys.Windows))
        {
            CaptureLabel.Text = "Add Ctrl, Alt, or Win…";
            e.Handled = true;
            return;
        }

        SelectedHotkey = HotkeyChoiceFactory.Create(key, modifiers);
        _listening = false;
        UpdateLabel();
        e.Handled = true;
    }

    private void OnLostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_listening) return;
        _listening = false;
        UpdateLabel();
    }

    private void UpdateLabel() => CaptureLabel.Text = _listening ? "Press a shortcut…" : SelectedHotkey?.Label ?? "Set shortcut";
}
