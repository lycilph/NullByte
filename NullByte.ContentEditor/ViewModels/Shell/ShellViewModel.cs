using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;

namespace NullByte.ContentEditor.ViewModels.Shell;

/// <summary>Owns persistent shell state and selects feature view models through navigation.</summary>
public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigationService;
    private readonly GraphViewModel graph;
    private readonly WizardsViewModel wizards;
    private readonly OverviewViewModel overview;
    private readonly PublishViewModel publish;
    private object activeSurface;

    public WorkspaceViewModel Workspace { get; }
    public object ActiveSurface
    {
        get => activeSurface;
        private set => SetProperty(ref activeSurface, value);
    }

    public ShellViewModel(WorkspaceViewModel workspace, GraphViewModel graph, WizardsViewModel wizards,
        OverviewViewModel overview, PublishViewModel publish, INavigationService navigationService)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        this.wizards = wizards ?? throw new ArgumentNullException(nameof(wizards));
        this.overview = overview ?? throw new ArgumentNullException(nameof(overview));
        this.publish = publish ?? throw new ArgumentNullException(nameof(publish));
        this.navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        activeSurface = Workspace;
        currentSurface = navigationService.CurrentSurface;
        navigationService.SurfaceChanged += OnSurfaceChanged;
        SelectSurface(currentSurface);
    }

    private void OnSurfaceChanged(object? sender, string surface) => SelectSurface(surface);

    private void SelectSurface(string surface)
    {
        CurrentSurface = surface;
        ActiveSurface = surface switch
        {
            "Workspace" => Workspace,
            "Graph" => graph,
            "Wizards" => wizards,
            "Overview" => overview,
            "Publish" => publish,
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, "Unknown editor surface.")
        };
    }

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
