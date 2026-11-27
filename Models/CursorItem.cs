namespace flowX.Models;

public sealed record CursorItem(string Name, string Path, string Format, System.Windows.Input.Cursor Cursor, bool IsBuiltIn = false);
