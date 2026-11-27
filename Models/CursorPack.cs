using System.Collections.ObjectModel;

namespace flowX.Models;

public sealed class CursorPack(string name, IEnumerable<CursorItem> cursors)
{
    public string Name { get; } = name;
    public ObservableCollection<CursorItem> Cursors { get; } = new(cursors);
    public int Count => Cursors.Count;
}
