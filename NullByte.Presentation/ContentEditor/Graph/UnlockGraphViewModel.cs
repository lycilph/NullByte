using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Presentation.ContentEditor.Documents;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.ContentEditor.Graph;

/// <summary>
/// WPF/Nodify-free view model for the cross-content unlock graph. Projects directly from the
/// in-memory content documents, preserves selection/camera and session node positions on refresh,
/// filters node kinds, and navigates selections back to the owning definition through the workspace callback.
/// </summary>
public sealed class UnlockGraphViewModel : ObservableObject
{
    private readonly ContentPackWorkspace workspace;
    private readonly Action<UnlockGraphTarget> navigate;
    private readonly RelayCommand<UnlockGraphNodeViewModel?> selectNodeCommand;
    private readonly RelayCommand<UnlockGraphEdgeViewModel?> selectEdgeCommand;
    private readonly RelayCommand centreOnSelectionCommand;
    private readonly RelayCommand requestFitCommand;
    private readonly RelayCommand requestLayoutCommand;
    private readonly RelayCommand zoomInCommand;
    private readonly RelayCommand zoomOutCommand;
    private readonly Dictionary<string, UnlockGraphPoint> sessionPositions = new(StringComparer.Ordinal);
    private readonly Dictionary<UnlockGraphNodeKind, UnlockGraphNodeFilterViewModel> filtersByKind = [];
    private string searchText = string.Empty;
    private bool searchNoMatch;
    private UnlockGraphNodeViewModel? selectedNode;
    private UnlockGraphEdgeViewModel? selectedEdge;
    private UnlockGraphPoint viewportLocation;
    private double viewportZoom = 1d;
    private bool suppressCameraTouch;
    private bool isCameraTouched;
    private int fitRequest;
    private int centreRequest;
    private UnlockGraphPoint centrePoint;
    private UnlockGraphNodeViewModel? centreNode;
    private int zoomInRequest;
    private int zoomOutRequest;
    private IReadOnlyList<ContentDiagnostic> diagnostics = [];
    private string statusText = string.Empty;
    private int orphanCount;
    private int cycleCount;
    private int missingCount;
    private int unreferencedSourceCount;
    private double layoutWidth;
    private double layoutHeight;

    public UnlockGraphViewModel(ContentPackWorkspace workspace, Action<UnlockGraphTarget> navigate)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(navigate);
        this.workspace = workspace;
        this.navigate = navigate;
        selectNodeCommand = new RelayCommand<UnlockGraphNodeViewModel?>(node => SelectNode(node));
        selectEdgeCommand = new RelayCommand<UnlockGraphEdgeViewModel?>(edge => SelectEdge(edge));
        centreOnSelectionCommand = new RelayCommand(CentreOnSelection);
        requestFitCommand = new RelayCommand(RequestFit);
        requestLayoutCommand = new RelayCommand(RequestLayout);
        zoomInCommand = new RelayCommand(ZoomIn);
        zoomOutCommand = new RelayCommand(ZoomOut);
        foreach (var kind in Enum.GetValues<UnlockGraphNodeKind>())
        {
            var filter = new UnlockGraphNodeFilterViewModel(kind, KindFilterLabel(kind), OnFilterChanged);
            NodeFilters.Add(filter);
            filtersByKind[kind] = filter;
        }
        Refresh([]);
    }

    public ObservableCollection<UnlockGraphNodeViewModel> Nodes { get; } = [];

    public ObservableCollection<UnlockGraphEdgeViewModel> Edges { get; } = [];

    public ObservableCollection<UnlockGraphNodeFilterViewModel> NodeFilters { get; } = [];

    public IReadOnlyList<ContentDiagnostic> Diagnostics
    {
        get => diagnostics;
        private set => SetProperty(ref diagnostics, value);
    }

    public string SearchText
    {
        get => searchText;
        set
        {
            var incoming = value ?? string.Empty;
            if (SetProperty(ref searchText, incoming))
                ApplySearch();
        }
    }

    public bool SearchNoMatch
    {
        get => searchNoMatch;
        private set => SetProperty(ref searchNoMatch, value);
    }

    public UnlockGraphNodeViewModel? SelectedNode
    {
        get => selectedNode;
        private set
        {
            if (SetProperty(ref selectedNode, value))
                OnPropertyChanged(nameof(SelectionStatus));
        }
    }

    public UnlockGraphEdgeViewModel? SelectedEdge
    {
        get => selectedEdge;
        private set
        {
            if (SetProperty(ref selectedEdge, value))
                OnPropertyChanged(nameof(SelectionStatus));
        }
    }

    public string SelectionStatus
    {
        get
        {
            if (SelectedNode is not null)
                return $"{SelectedNode.KindLabel}: {SelectedNode.Label}";
            if (SelectedEdge is not null)
                return $"{SelectedEdge.Label}: {SelectedEdge.SourceNode.Label} -> {SelectedEdge.TargetNode.Label}";
            return "Nothing selected";
        }
    }

    public string CountsText
    {
        get => statusText;
        private set => SetProperty(ref statusText, value);
    }

    public int OrphanCount
    {
        get => orphanCount;
        private set => SetProperty(ref orphanCount, value);
    }

    public int CycleCount
    {
        get => cycleCount;
        private set => SetProperty(ref cycleCount, value);
    }

    public int MissingCount
    {
        get => missingCount;
        private set => SetProperty(ref missingCount, value);
    }

    public int UnreferencedSourceCount
    {
        get => unreferencedSourceCount;
        private set => SetProperty(ref unreferencedSourceCount, value);
    }

    public double LayoutWidth
    {
        get => layoutWidth;
        private set => SetProperty(ref layoutWidth, value);
    }

    public double LayoutHeight
    {
        get => layoutHeight;
        private set => SetProperty(ref layoutHeight, value);
    }

    public IRelayCommand SelectNodeCommand => selectNodeCommand;

    public IRelayCommand SelectEdgeCommand => selectEdgeCommand;

    public IRelayCommand CentreOnSelectionCommand => centreOnSelectionCommand;

    public IRelayCommand RequestFitCommand => requestFitCommand;

    public IRelayCommand LayoutCommand => requestLayoutCommand;

    public IRelayCommand ZoomInCommand => zoomInCommand;

    public IRelayCommand ZoomOutCommand => zoomOutCommand;

    public UnlockGraphPoint ViewportLocation
    {
        get => viewportLocation;
        set
        {
            if (SetProperty(ref viewportLocation, value) && !suppressCameraTouch)
                IsCameraTouched = true;
        }
    }

    public double ViewportZoom
    {
        get => viewportZoom;
        set
        {
            if (SetProperty(ref viewportZoom, value) && !suppressCameraTouch)
                IsCameraTouched = true;
        }
    }

    public bool IsCameraTouched
    {
        get => isCameraTouched;
        private set => SetProperty(ref isCameraTouched, value);
    }

    public int FitRequest
    {
        get => fitRequest;
        private set => SetProperty(ref fitRequest, value);
    }

    public int CentreRequest
    {
        get => centreRequest;
        private set => SetProperty(ref centreRequest, value);
    }

    public UnlockGraphPoint CentrePoint
    {
        get => centrePoint;
        private set => SetProperty(ref centrePoint, value);
    }

    public UnlockGraphNodeViewModel? CentreNode
    {
        get => centreNode;
        private set => SetProperty(ref centreNode, value);
    }

    public int ZoomInRequest
    {
        get => zoomInRequest;
        private set => SetProperty(ref zoomInRequest, value);
    }

    public int ZoomOutRequest
    {
        get => zoomOutRequest;
        private set => SetProperty(ref zoomOutRequest, value);
    }

    public void BeginCameraMove() => suppressCameraTouch = true;

    public void EndCameraMove() => suppressCameraTouch = false;

    public void Refresh(IReadOnlyList<ContentDiagnostic> workspaceDiagnostics)
    {
        ArgumentNullException.ThrowIfNull(workspaceDiagnostics);
        var selectedNodeId = SelectedNode?.Id;
        var selectedEdgeId = SelectedEdge?.Id;
        var projection = UnlockGraphProjector.Project(workspace);
        var layout = UnlockGraphLayoutEngine.Compute(projection);
        LayoutWidth = layout.Width;
        LayoutHeight = layout.Height;
        var projectedIds = projection.Nodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var stale in sessionPositions.Keys.Where(id => !projectedIds.Contains(id)).ToArray())
            sessionPositions.Remove(stale);
        foreach (var filter in NodeFilters)
            filter.Count = projection.Nodes.Count(node => node.Kind == filter.Kind);

        var nodeViewModels = new Dictionary<string, UnlockGraphNodeViewModel>(StringComparer.Ordinal);
        foreach (var node in projection.Nodes)
        {
            var matchingDiagnostics = FindMatchingDiagnostics(
                workspaceDiagnostics,
                node.DefinitionId,
                node.JsonPath);
            var effective = node with
            {
                Diagnostics = node.Diagnostics
                    .Concat(matchingDiagnostics)
                    .Distinct()
                    .ToArray()
            };
            var position = sessionPositions.TryGetValue(node.Id, out var moved)
                ? moved
                : layout.Positions.TryGetValue(node.Id, out var found)
                    ? found
                    : new UnlockGraphPoint(0, 0);
            nodeViewModels[node.Id] = new UnlockGraphNodeViewModel(effective, position, OnNodeMoved);
        }

        var edgeViewModels = new List<UnlockGraphEdgeViewModel>();
        foreach (var edge in projection.Edges)
        {
            if (!nodeViewModels.TryGetValue(edge.SourceId, out var source) ||
                !nodeViewModels.TryGetValue(edge.TargetId, out var target))
            {
                continue;
            }
            var matchingDiagnostics = FindMatchingDiagnostics(
                workspaceDiagnostics,
                edge.Target?.DefinitionIdentity,
                edge.Target?.JsonPath);
            var effective = edge with
            {
                Diagnostics = edge.Diagnostics
                    .Concat(matchingDiagnostics)
                    .Distinct()
                    .ToArray()
            };
            edgeViewModels.Add(new UnlockGraphEdgeViewModel(effective, source, target));
        }

        Nodes.Clear();
        foreach (var node in nodeViewModels.Values)
            Nodes.Add(node);
        Edges.Clear();
        foreach (var edge in edgeViewModels)
            Edges.Add(edge);

        if (selectedNodeId is not null && nodeViewModels.TryGetValue(selectedNodeId, out var restoredNode))
            SelectedNode = restoredNode;
        else
            SelectedNode = null;
        if (selectedEdgeId is not null)
            SelectedEdge = edgeViewModels.FirstOrDefault(edge => string.Equals(edge.Id, selectedEdgeId, StringComparison.Ordinal));
        else
            SelectedEdge = null;
        if (SelectedNode is not null)
            SelectedNode.IsSelected = true;
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = true;

        Diagnostics = projection.Diagnostics
            .Concat(workspaceDiagnostics)
            .Distinct()
            .OrderBy(diagnostic => diagnostic.Code, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.SourceFile, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.DefinitionId, StringComparer.Ordinal)
            .ThenBy(diagnostic => diagnostic.JsonPath, StringComparer.Ordinal)
            .ToArray();
        OrphanCount = projection.Nodes.Count(node => node.IsOrphan);
        CycleCount = projection.Nodes.Count(node => node.IsCycle);
        MissingCount = projection.Nodes.Count(node => node.Kind == UnlockGraphNodeKind.MissingReference);
        UnreferencedSourceCount = projection.Nodes.Count(node => node.IsUnreferencedSource);
        ApplyVisibility();
        ApplySearch();
        UpdateCountsText();
    }

    public void SelectNode(UnlockGraphNodeViewModel? node, bool navigateToTarget = true)
    {
        if (SelectedEdge is not null)
        {
            SelectedEdge.IsSelected = false;
            SelectedEdge = null;
        }
        if (SelectedNode is not null)
            SelectedNode.IsSelected = false;
        SelectedNode = node;
        if (node is not null)
        {
            node.IsSelected = true;
            if (navigateToTarget && node.Target is not null)
                navigate(node.Target);
        }
    }

    public void SelectEdge(UnlockGraphEdgeViewModel? edge)
    {
        if (SelectedNode is not null)
        {
            SelectedNode.IsSelected = false;
            SelectedNode = null;
        }
        if (SelectedEdge is not null)
            SelectedEdge.IsSelected = false;
        SelectedEdge = edge;
        if (edge is not null)
        {
            edge.IsSelected = true;
            if (edge.TargetNavigation is not null)
                navigate(edge.TargetNavigation);
        }
    }

    public void SelectFirstSearchMatch()
    {
        var match = Nodes.FirstOrDefault(node => node.IsVisible && !node.IsDimmed);
        if (match is not null)
        {
            SelectNode(match);
            CentreOnNode(match);
        }
    }

    public void CentreOnNode(UnlockGraphNodeViewModel node)
    {
        CentreNode = node;
        CentrePoint = new UnlockGraphPoint(
            node.X + node.NodeWidth / 2d,
            node.Y + node.NodeHeight / 2d);
        CentreRequest++;
    }

    private void CentreOnSelection()
    {
        if (SelectedNode is not null)
        {
            CentreOnNode(SelectedNode);
            return;
        }
        if (SelectedEdge is not null)
        {
            var source = SelectedEdge.SourceNode;
            var target = SelectedEdge.TargetNode;
            CentreNode = target;
            CentrePoint = new UnlockGraphPoint(
                ((source.X + source.NodeWidth / 2d) + (target.X + target.NodeWidth / 2d)) / 2d,
                ((source.Y + source.NodeHeight / 2d) + (target.Y + target.NodeHeight / 2d)) / 2d);
            CentreRequest++;
        }
    }

    private void RequestFit()
    {
        IsCameraTouched = false;
        FitRequest++;
    }

    private void RequestLayout()
    {
        var visibleNodes = Nodes.Where(node => node.IsVisible).ToArray();
        if (visibleNodes.Length == 0)
        {
            IsCameraTouched = false;
            FitRequest++;
            return;
        }
        var visibleIds = visibleNodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal);
        var layout = UnlockGraphLayoutEngine.Compute(new UnlockGraphProjection(
            visibleNodes.Select(node => node.Definition).ToArray(),
            Edges
                .Where(edge => edge.IsVisible &&
                    visibleIds.Contains(edge.SourceNode.Id) &&
                    visibleIds.Contains(edge.TargetNode.Id))
                .Select(edge => edge.Definition)
                .ToArray(),
            []));
        foreach (var node in visibleNodes)
        {
            if (layout.Positions.TryGetValue(node.Id, out var position))
                node.LocationPoint = position;
        }
        LayoutWidth = layout.Width;
        LayoutHeight = layout.Height;
        IsCameraTouched = false;
        FitRequest++;
    }

    private void OnNodeMoved(string nodeId, UnlockGraphPoint position) =>
        sessionPositions[nodeId] = position;

    private void OnFilterChanged()
    {
        ApplyVisibility();
        ApplySearch();
        UpdateCountsText();
    }

    private void ApplyVisibility()
    {
        foreach (var node in Nodes)
        {
            node.IsVisible = !filtersByKind.TryGetValue(node.Kind, out var filter) || filter.IsVisible;
        }
        foreach (var edge in Edges)
            edge.IsVisible = edge.SourceNode.IsVisible && edge.TargetNode.IsVisible;
        if (SelectedNode is not null && !SelectedNode.IsVisible)
        {
            SelectedNode.IsSelected = false;
            SelectedNode = null;
        }
        if (SelectedEdge is not null && !SelectedEdge.IsVisible)
        {
            SelectedEdge.IsSelected = false;
            SelectedEdge = null;
        }
    }

    private void UpdateCountsText()
    {
        var visibleNodes = Nodes.Count(node => node.IsVisible);
        var visibleEdges = Edges.Count(edge => edge.IsVisible);
        CountsText =
            $"{visibleNodes}/{Nodes.Count} nodes visible · {visibleEdges}/{Edges.Count} edges · " +
            $"{OrphanCount} orphan unlocks · {CycleCount} cyclic nodes · {MissingCount} missing refs · {Diagnostics.Count} diagnostics";
    }

    private static string KindFilterLabel(UnlockGraphNodeKind kind) => kind switch
    {
        UnlockGraphNodeKind.Initial => "Sources",
        UnlockGraphNodeKind.Unlock => "Unlocks",
        UnlockGraphNodeKind.Rule => "Rules",
        UnlockGraphNodeKind.Milestone => "Milestones",
        UnlockGraphNodeKind.Program => "Programs",
        UnlockGraphNodeKind.Hardware => "Hardware",
        UnlockGraphNodeKind.JournalGuide => "Journal guides",
        UnlockGraphNodeKind.Condition => "Conditions",
        UnlockGraphNodeKind.MissingReference => "Missing references",
        _ => kind.ToString()
    };

    private void ZoomIn()
    {
        IsCameraTouched = true;
        ZoomInRequest++;
    }

    private void ZoomOut()
    {
        IsCameraTouched = true;
        ZoomOutRequest++;
    }

    private void ApplySearch()
    {
        var query = SearchText.Trim();
        var visibleNodes = Nodes.Where(node => node.IsVisible).ToArray();
        var matchingIds = query.Length == 0
            ? visibleNodes.Select(node => node.Id).ToHashSet(StringComparer.Ordinal)
            : visibleNodes
                .Where(node => MatchesSearch(node, query))
                .Select(node => node.Id)
                .ToHashSet(StringComparer.Ordinal);
        foreach (var node in Nodes)
            node.IsDimmed = node.IsVisible && query.Length > 0 && !matchingIds.Contains(node.Id);
        foreach (var edge in Edges)
        {
            edge.IsDimmed = query.Length > 0 &&
                edge.IsVisible &&
                !matchingIds.Contains(edge.SourceNode.Id) &&
                !matchingIds.Contains(edge.TargetNode.Id);
        }
        SearchNoMatch = query.Length > 0 && matchingIds.Count == 0;
    }

    private static bool MatchesSearch(UnlockGraphNodeViewModel node, string query) =>
        node.Label.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.Detail.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
        node.KindLabel.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<ContentDiagnostic> FindMatchingDiagnostics(
        IReadOnlyList<ContentDiagnostic> diagnostics,
        string? definitionId,
        string? jsonPath)
    {
        if (diagnostics.Count == 0)
            return [];
        return diagnostics
            .Where(diagnostic =>
                (!string.IsNullOrWhiteSpace(definitionId) &&
                 !string.IsNullOrWhiteSpace(diagnostic.DefinitionId) &&
                 string.Equals(diagnostic.DefinitionId, definitionId, StringComparison.Ordinal)) ||
                (jsonPath is not null &&
                 !string.IsNullOrWhiteSpace(diagnostic.JsonPath) &&
                 (string.Equals(diagnostic.JsonPath, jsonPath, StringComparison.Ordinal) ||
                  diagnostic.JsonPath.StartsWith(jsonPath + "/", StringComparison.Ordinal))))
            .ToArray();
    }
}
