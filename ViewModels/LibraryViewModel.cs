using System.Collections.ObjectModel;
using flowX.Models;

namespace flowX.ViewModels;

public sealed class LibraryViewModel(ObservableCollection<PresetEntry> presets)
{
    public ObservableCollection<PresetEntry> Presets { get; } = presets;
}
