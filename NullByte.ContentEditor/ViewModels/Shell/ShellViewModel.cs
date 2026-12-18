using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.ContentEditor.Services.Content;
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
    private readonly IContentSessionService? contentSession;
    private object activeSurface;

    public WorkspaceViewModel Workspace { get; }
    public DrawerViewModel Drawer { get; }
    public object ActiveSurface
    {
        get => activeSurface;
        private set => SetProperty(ref activeSurface, value);
    }

    public string ContentRootDisplay => contentSession?.LoadResult.Root.Path ?? "Content root unavailable";
    public string ContentIdentityDisplay => contentSession is null
        ? "Content not loaded"
        : $"{contentSession.LoadResult.Root.ContentId} · v{contentSession.LoadResult.Root.ContentVersion}";
    public string ContentLoadStatus => contentSession is null
        ? "No content session"
        : contentSession.LoadResult.HasErrors
            ? $"{contentSession.LoadResult.Files.Count(file => file.Error is not null)} file load error(s)"
            : $"{contentSession.LoadResult.Files.Count} files loaded";
    public IReadOnlyList<string> ContentLoadErrors =>
        contentSession?.LoadResult.Files
            .Where(file => file.Error is not null)
            .Select(file => $"{file.Key}: {file.Error}")
            .ToArray() ?? [];

    public string ContentLoadErrorSummary => ContentLoadErrors.Count == 0
        ? "No file load errors."
        : string.Join(Environment.NewLine, ContentLoadErrors);

    public ShellViewModel(
        WorkspaceViewModel workspace,
        GraphViewModel graph,
        WizardsViewModel wizards,
        OverviewViewModel overview,
        PublishViewModel publish,
        DrawerViewModel drawer,
        INavigationService navigationService,
        IContentSessionService? contentSession = null)
    {
        Workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        this.graph = graph ?? throw new ArgumentNullException(nameof(graph));
        this.wizards = wizards ?? throw new ArgumentNullException(nameof(wizards));
        this.overview = overview ?? throw new ArgumentNullException(nameof(overview));
        this.publish = publish ?? throw new ArgumentNullException(nameof(publish));
        Drawer = drawer ?? throw new ArgumentNullException(nameof(drawer));
        this.navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));
        this.contentSession = contentSession;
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
