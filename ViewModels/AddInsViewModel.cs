using System.Collections.ObjectModel;
using flowX.Models;

namespace flowX.ViewModels;

public sealed class AddInsViewModel
{
    public ObservableCollection<AddInEntry> AddIns { get; } = new()
    {
        new("Precision Scope", "A live spyglass focus ring that dims the scene and enlarges the area under your pointer.", "◎", "Scope", "READY"),
        new("Cursor Workshop", "Bring in still or animated Windows cursors and preview them before applying.", "⌖", "Cursor", "READY"),
        new("Preset Exchange", "Browse your local crosshair packs, then open any setup in the editor.", "▦", "Library", "READY")
    };
}
