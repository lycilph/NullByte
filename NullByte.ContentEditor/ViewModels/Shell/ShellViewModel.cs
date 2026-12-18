using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.ContentEditor.Services.Navigation;

namespace NullByte.ContentEditor.ViewModels.Shell;

/// <summary>
/// Owns shell navigation state and forwards navigation intent to the WPF shell.
/// View construction remains in the view layer and is resolved in a later F1.1 step.
/// </summary>
public partial class ShellViewModel : ObservableObject
{
    public WorkspaceViewModel Workspace { get; }

    private readonly INavigationService navigationService;

    public ShellViewModel(WorkspaceViewModel workspace, INavigationService navigationService)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        this.navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        currentSurface = navigationService.CurrentSurface;
        navigationService.SurfaceChanged += OnSurfaceChanged;
    }

    private void OnSurfaceChanged(object? sender, string surface) => CurrentSurface = surface;

    [ObservableProperty]
    private string currentSurface = "Workspace";

    public string CurrentSurfaceLabel => $"  /  {CurrentSurface.ToUpperInvariant()}";

    partial void OnCurrentSurfaceChanged(string value) => OnPropertyChanged(nameof(CurrentSurfaceLabel));

    [ObservableProperty]
    private bool isDrawerExpanded = true;

    [ObservableProperty]
    private string selectedDrawerTab = "Problems";

    public double DrawerHeight => IsDrawerExpanded ? 205 : 36;
    public bool IsDrawerContentVisible => IsDrawerExpanded;
    public string DrawerToggleGlyph => IsDrawerExpanded ? "⌄" : "›";
    public string DrawerToggleToolTip => IsDrawerExpanded ? "Collapse bottom panel" : "Expand bottom panel";
    public bool IsProblemsPanelVisible => SelectedDrawerTab == "Problems";
    public bool IsJsonPanelVisible => SelectedDrawerTab == "JSON";
    public bool IsOutputPanelVisible => SelectedDrawerTab == "Output";

    partial void OnIsDrawerExpandedChanged(bool value)
    {
        OnPropertyChanged(nameof(DrawerHeight));
        OnPropertyChanged(nameof(IsDrawerContentVisible));
        OnPropertyChanged(nameof(DrawerToggleGlyph));
        OnPropertyChanged(nameof(DrawerToggleToolTip));
    }

    partial void OnSelectedDrawerTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsProblemsPanelVisible));
        OnPropertyChanged(nameof(IsJsonPanelVisible));
        OnPropertyChanged(nameof(IsOutputPanelVisible));
    }

    [RelayCommand]
    private void ToggleDrawer() => IsDrawerExpanded = !IsDrawerExpanded;

    [RelayCommand]
    private void SelectDrawerTab(string tab)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tab);
        if (tab is not ("Problems" or "JSON" or "Output"))
            throw new ArgumentOutOfRangeException(nameof(tab), tab, "Unknown drawer tab.");

        SelectedDrawerTab = tab;
    }

    [RelayCommand]
    private void Navigate(string surface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surface);
        navigationService.Navigate(surface);
    }

}
