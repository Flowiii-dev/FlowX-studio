namespace flowX.Models;

public sealed record NavigationItem(string Label, string Icon, string Section);
public sealed record HotkeyChoice(string Label, System.Windows.Input.Key Key, System.Windows.Input.ModifierKeys Modifiers);
