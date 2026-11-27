using flowX.Services;

namespace flowX.ViewModels;

public sealed class ScopeStudioViewModel : ViewModelBase
{
    private readonly OverlayService _overlay;
    public ScopeStudioViewModel(CrosshairStudioViewModel settings, OverlayService overlay)
    {
        Settings = settings; _overlay = overlay;
        _overlay.StateChanged += (_, _) => OnPropertyChanged(nameof(ToggleLabel));
        _overlay.StateChanged += (_, _) => OnPropertyChanged(nameof(RightButtonEnabled));
        ToggleFocusCommand = new RelayCommand(_ => { _overlay.ToggleScope(); OnPropertyChanged(nameof(ToggleLabel)); });
    }
    public CrosshairStudioViewModel Settings { get; }
    public string[] MonitorChoices => Settings.ScopeMonitorChoices;
    public bool IsPinned => _overlay.ScopePinned;
    public string ToggleLabel => IsPinned ? "◎  Turn Scope off" : "◎  Pin Scope on";
    public bool RightButtonEnabled { get => _overlay.ScopeRightButtonEnabled; set { if (value != RightButtonEnabled) _overlay.ToggleScopeRightButton(); } }
    public RelayCommand ToggleFocusCommand { get; }
}
