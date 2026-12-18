using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.Services.Navigation;
using NullByte.ContentEditor.ViewModels.Workspace;
using NullByte.ContentEditor.ViewModels.Graph;
using NullByte.ContentEditor.ViewModels.Wizards;
using NullByte.ContentEditor.ViewModels.Overview;
using NullByte.ContentEditor.ViewModels.Publish;
using NullByte.ContentEditor.ViewModels.Drawer;

namespace NullByte.ContentEditor.ViewModels.Shell;

/// <summary>Owns persistent shell navigation and selects the active feature view model.</summary>
public partial class ShellViewModel : ObservableObject
{
    private readonly INavigationService navigationService;
    private readonly GraphViewModel graph;
    private readonly WizardsViewModel wizards;
    private readonly OverviewViewModel overview;
    private readonly PublishViewModel publish;
    private object activeSurface;

    public WorkspaceViewModel Workspace { get; }
    public DrawerViewModel Drawer { get; }
    public object ActiveSurface
    {
        get => activeSurface;
        private set => SetProperty(ref activeSurface, value);
    }

    public ShellViewModel(WorkspaceViewModel workspace, GraphViewModel graph, WizardsViewModel wizards,
        OverviewViewModel overview, PublishViewModel publish, DrawerViewModel drawer, INavigationService navigationService)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        this.wizards = wizards ?? throw new ArgumentNullException(nameof(wizards));
        this.overview = overview ?? throw new ArgumentNullException(nameof(overview));
        this.publish = publish ?? throw new ArgumentNullException(nameof(publish));
        Drawer = drawer ?? throw new ArgumentNullException(nameof(drawer));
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

    [RelayCommand]
    private void Navigate(string surface)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(surface);
        navigationService.Navigate(surface);
    }
}
