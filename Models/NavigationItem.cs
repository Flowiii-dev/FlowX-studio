namespace flowX.Models;

public sealed record NavigationItem(string Label, string Icon, string Section);
public sealed record HotkeyChoice(string Label, System.Windows.Input.Key Key, System.Windows.Input.ModifierKeys Modifiers);

public static class HotkeyChoiceFactory
{
    public static HotkeyChoice Create(System.Windows.Input.Key key, System.Windows.Input.ModifierKeys modifiers) =>
        new(key == System.Windows.Input.Key.None ? "Not set" : Format(modifiers, key), key, modifiers);

    public static string Format(System.Windows.Input.ModifierKeys modifiers, System.Windows.Input.Key key) =>
        (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Control) ? "Ctrl + " : "") +
        (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Alt) ? "Alt + " : "") +
        (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Shift) ? "Shift + " : "") +
        (modifiers.HasFlag(System.Windows.Input.ModifierKeys.Windows) ? "Win + " : "") + key;
}
