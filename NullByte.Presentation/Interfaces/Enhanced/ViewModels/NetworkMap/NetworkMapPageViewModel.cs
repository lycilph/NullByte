using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;

/// <summary>
/// Presentation model for the full-window Network Map page. Loads topology only while
/// active through the shared Enhanced query-page lifecycle; graph structure and layout
/// come from <see cref="NetworkTopology"/>, the Recon List projection from
/// <see cref="NetworkMapFilter"/>, and Connect acceptance from Core's overview answer.
/// </summary>
public sealed partial class NetworkMapPageViewModel : EnhancedQueryPageViewModel
{
    private const string NoServersDiscoveredMessage = "No servers have been discovered — use `scan` from a connected server.";

    private readonly NetworkMapTrayDecoratorViewModel trayDecorator = new();
    private int lastKnownDiscoveredCount = -1;
    private string lastKnownCurrentServer = string.Empty;
    private bool hasConnectCapability;
    private long detailsRequest;
    private bool selectionInitialized;
    private bool suppressCameraTouch;
    private bool worldLoaded;
    private HashSet<ServerId> knownServerIds = [];
    private Dictionary<ServerId, int> stableRanks = [];
    private Dictionary<ServerId, NetworkMapNodeViewModel> nodesById = [];
    private NetworkMapNodeViewModel? currentServerNode;

    public NetworkMapPageViewModel(IGameSession session, IDispatcher dispatcher, IRelayCommand? backCommand = null)
        : base(session, dispatcher)
    {
        Title = "Network Map";
        Header = new PageHeaderViewModel("Network Map", backCommand);
        SetContextStatus("Network topology unavailable.");
        Decorators.Add(trayDecorator);
    }

    public PageHeaderViewModel Header { get; }

    /// <summary>Every discovered server, in DTO order. Drives counts and the graph.</summary>
    public ObservableCollection<NetworkMapNodeViewModel> AllServers { get; } = [];

    /// <summary>Search/filter/sort projection of <see cref="AllServers"/> for the Recon List.</summary>
    public ObservableCollection<NetworkMapNodeViewModel> VisibleServers { get; } = [];

    public ObservableCollection<NetworkMapConnectionViewModel> Connections { get; } = [];

    /// <summary>Single tray decorator outlining the unreachable-server tray in the graph.</summary>
    public ObservableCollection<NetworkMapTrayDecoratorViewModel> Decorators { get; } = [];

    /// <summary>Scaled home-anchored layout for the inspector mini-map (list view).</summary>
    [ObservableProperty]
    public partial IReadOnlyList<NetworkMapMiniMapNodeViewModel> MiniMapNodes { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<NetworkMapMiniMapEdgeViewModel> MiniMapEdges { get; set; } = [];

    [ObservableProperty]
    public partial double MiniMapHeight { get; set; } = 176;

    [ObservableProperty]
    public partial bool SearchNoMatch { get; set; }

    /// <summary>False = Tactical Graph, true = Recon List. Per-visit only; not persisted.</summary>
    [ObservableProperty]
    public partial bool IsListView { get; set; }

    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>The single selection shared by both views; null = nothing selected.</summary>
    [ObservableProperty]
    public partial NetworkMapNodeViewModel? SelectedServer { get; set; }

    /// <summary>What the inspector shows: the selection, or the current server when nothing is selected.</summary>
    [ObservableProperty]
    public partial NetworkMapNodeViewModel? InspectorServer { get; set; }

    [ObservableProperty]
    public partial bool FilterReachable { get; set; }

    [ObservableProperty]
    public partial bool FilterRoot { get; set; }

    [ObservableProperty]
    public partial bool FilterBackdoor { get; set; }

    [ObservableProperty]
    public partial bool FilterPortsReady { get; set; }

    /// <summary>Index into <see cref="NetworkMapSortMode"/>; 0 = Distance from you (default).</summary>
    [ObservableProperty]
    public partial int SortIndex { get; set; }

    public NetworkMapSortMode SortMode => (NetworkMapSortMode)SortIndex;

    [ObservableProperty]
    public partial string CountsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string VisibleCountText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectionStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool CanConnect { get; set; }

    [ObservableProperty]
    public partial string ConnectReason { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetailsStatus))]
    public partial bool HasDetails { get; set; }

    [ObservableProperty]
    public partial bool IsDetailsLoading { get; set; }

    [ObservableProperty]
    public partial string DetailsStatusText { get; set; } = string.Empty;

    public bool HasDetailsStatus => !HasDetails;

    [ObservableProperty]
    public partial string DetailsMoneyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsSecurityText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsRequiredHackingLevelText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsDifficultyText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsGrowthText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsRamText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsSupportedPortsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsOpenPortsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsRequiredPortsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsRootText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsBackdoorText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DetailsNeighboursText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasServers { get; set; }

    [ObservableProperty]
    public partial bool HasVisibleServers { get; set; }

    [ObservableProperty]
    public partial bool ShowInspectorPlaceholder { get; set; } = true;

    /// <summary>Unlocked but nothing discovered yet (zero-discovered overlay).</summary>
    [ObservableProperty]
    public partial bool ShowZeroDiscoveredState { get; set; }

    /// <summary>Servers exist but search/filters exclude all of them (list zero-match overlay).</summary>
    [ObservableProperty]
    public partial bool ShowZeroMatchState { get; set; }

    /// <summary>Inspector mini-map width; the single source for the XAML canvas and the scale maths.</summary>
    public double MiniMapWidth => 268;

    // Camera state, two-way bound to the editor viewport by the view. Manual
    // movement (any change not made inside Begin/EndCameraMove) ends auto-fit.

    [ObservableProperty]
    public partial NetworkMapPoint ViewportLocation { get; set; }

    [ObservableProperty]
    public partial double ViewportZoom { get; set; } = 1.0;

    [ObservableProperty]
    public partial bool IsCameraTouched { get; set; }

    [ObservableProperty]
    public partial int NewHostCount { get; set; }

    public bool ShowNewHosts => NewHostCount > 0;

    /// <summary>Incremented to ask the view to fit the whole world (FIT).</summary>
    [ObservableProperty]
    public partial int FitRequest { get; set; }

    /// <summary>Incremented to ask the view to centre on <see cref="CentrePoint"/>.</summary>
    [ObservableProperty]
    public partial int CentreRequest { get; set; }

    [ObservableProperty]
    public partial NetworkMapPoint CentrePoint { get; set; }

    /// <summary>The server the view should focus after applying a centre request.</summary>
    [ObservableProperty]
    public partial NetworkMapNodeViewModel? CentreNode { get; set; }

    [ObservableProperty]
    public partial int ZoomInRequest { get; set; }

    [ObservableProperty]
    public partial int ZoomOutRequest { get; set; }

    /// <summary>Marks subsequent viewport changes as programmatic (view-initiated fit/centre/zoom).</summary>
    public void BeginCameraMove() => suppressCameraTouch = true;

    public void EndCameraMove() => suppressCameraTouch = false;

    [RelayCommand]
    private void ShowGraph() => IsListView = false;

    [RelayCommand]
    private void ShowList() => IsListView = true;

    /// <summary>
    /// Selects a server in both views. If it is currently filtered out of the
    /// list, search and filters are cleared first (sort preserved) so the
    /// inspector and both views never disagree about the selection.
    /// </summary>
    [RelayCommand]
    private void SelectServer(NetworkMapNodeViewModel? node)
    {
        if (node is null)
        {
            SelectedServer = null;
            return;
        }

        if (!VisibleServers.Contains(node))
        {
            SearchText = string.Empty;
            FilterReachable = false;
            FilterRoot = false;
            FilterBackdoor = false;
            FilterPortsReady = false;
        }

        if (node.IsNew)
            node.IsNew = false;
        SelectedServer = node;
    }

    [RelayCommand]
    private void ClearSelection() => SelectedServer = null;

    [RelayCommand]
    private void ToggleReachableFilter() => FilterReachable = !FilterReachable;

    [RelayCommand]
    private void ToggleRootFilter() => FilterRoot = !FilterRoot;

    [RelayCommand]
    private void ToggleBackdoorFilter() => FilterBackdoor = !FilterBackdoor;

    [RelayCommand]
    private void TogglePortsReadyFilter() => FilterPortsReady = !FilterPortsReady;

    [RelayCommand]
    private void ClearAllFilters()
    {
        SearchText = string.Empty;
        FilterReachable = false;
        FilterRoot = false;
        FilterBackdoor = false;
        FilterPortsReady = false;
    }

    [RelayCommand]
    private void RequestFit()
    {
        IsCameraTouched = false;
        NewHostCount = 0;
        FitRequest++;
    }

    [RelayCommand]
    private void CentreOnCurrent()
    {
        if (currentServerNode is not { } current)
            return;
        CentreOnNode(current);
    }

    /// <summary>Asks the view to centre the graph camera on a server (search-to-locate).</summary>
    public void CentreOnNode(NetworkMapNodeViewModel node)
    {
        CentreNode = node;
        CentrePoint = new NetworkMapPoint(node.X + node.NodeWidth / 2, node.Y + node.NodeHeight / 2);
        CentreRequest++;
    }

    [RelayCommand]
    private void ZoomIn()
    {
        IsCameraTouched = true;
        ZoomInRequest++;
    }

    [RelayCommand]
    private void ZoomOut()
    {
        IsCameraTouched = true;
        ZoomOutRequest++;
    }

    /// <summary>
    /// Submits the existing Connect command for the selected server. Presentation
    /// eligibility is only a UX hint; Core re-validates authoritatively and its
    /// rejection message is shown in the status line. Never throws.
    /// </summary>
    [RelayCommand]
    private async Task ConnectToSelectedAsync()
    {
        var target = SelectedServer;
        if (target is null || !CanConnect)
            return;

        await StartAsync(
            new ConnectCommand(target.Hostname),
            hostname => $"Connected to {hostname}.",
            "Connection rejected.");
    }

    /// <summary>
    /// Graph keyboard navigation: moves the selection to the best adjacent
    /// server in the given direction (nearest layer/position first).
    /// Returns false when no neighbour lies that way.
    /// </summary>
    public bool TrySelectNeighbourByKeyboard(NetworkMapDirection direction, NetworkMapNodeViewModel? reference = null)
    {
        var origin = reference ?? SelectedServer ?? currentServerNode;
        if (origin is null)
            return false;

        var candidates = direction switch
        {
            NetworkMapDirection.Right => origin.Neighbours
                .Where(candidate => candidate.X > origin.X + 1)
                .OrderBy(candidate => candidate.X)
                .ThenBy(candidate => Math.Abs(candidate.Y - origin.Y))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapDirection.Left => origin.Neighbours
                .Where(candidate => candidate.X < origin.X - 1)
                .OrderByDescending(candidate => candidate.X)
                .ThenBy(candidate => Math.Abs(candidate.Y - origin.Y))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapDirection.Down => origin.Neighbours
                .Where(candidate => candidate.Y > origin.Y + 1)
                .OrderBy(candidate => candidate.Y)
                .ThenBy(candidate => Math.Abs(candidate.X - origin.X))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapDirection.Up => origin.Neighbours
                .Where(candidate => candidate.Y < origin.Y - 1)
                .OrderByDescending(candidate => candidate.Y)
                .ThenBy(candidate => Math.Abs(candidate.X - origin.X))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            _ => Enumerable.Empty<NetworkMapNodeViewModel>(),
        };

        var target = candidates.FirstOrDefault();
        if (target is null)
            return false;
        SelectServer(target);
        return true;
    }

    partial void OnSelectedServerChanged(NetworkMapNodeViewModel? value) => RefreshSelectionState();

    partial void OnSearchTextChanged(string value)
    {
        RebuildVisibleServers();
        UpdateDimming();
    }

    partial void OnFilterReachableChanged(bool value) => RebuildVisibleServers();

    partial void OnFilterRootChanged(bool value) => RebuildVisibleServers();

    partial void OnFilterBackdoorChanged(bool value) => RebuildVisibleServers();

    partial void OnFilterPortsReadyChanged(bool value) => RebuildVisibleServers();

    partial void OnSortIndexChanged(int value)
    {
        OnPropertyChanged(nameof(SortMode));
        RebuildVisibleServers();
    }

    partial void OnIsListViewChanged(bool value)
    {
        UpdateShowInspectorPlaceholder();
        UpdateSelectionStatus();
        UpdateSearchNoMatch();
    }

    partial void OnViewportLocationChanged(NetworkMapPoint value)
    {
        if (worldLoaded && !suppressCameraTouch)
            IsCameraTouched = true;
    }

    partial void OnViewportZoomChanged(double value)
    {
        if (worldLoaded && !suppressCameraTouch)
            IsCameraTouched = true;
    }

    partial void OnNewHostCountChanged(int value) => OnPropertyChanged(nameof(ShowNewHosts));

    protected override void OnActivated()
    {
        selectionInitialized = false;
        suppressCameraTouch = false;
        worldLoaded = false;
        IsCameraTouched = false;
        NewHostCount = 0;
        CancelDetailsLoad();

        var view = Session.Current;
        lastKnownDiscoveredCount = view.Player.DiscoveredServerCount;
        lastKnownCurrentServer = view.Player.CurrentServer;
        hasConnectCapability = view.Unlocks.Unlocked.Contains(UnlockIds.NetworkConnect, StringComparer.Ordinal);
    }

    protected override void OnDeactivated()
    {
        suppressCameraTouch = false;
        CancelDetailsLoad();
    }

    protected override void OnRuntimeReplaced()
    {
        ResetPageState();
    }

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is ServersDiscovered
            or ServerConnected
            or RootAccessGranted
            or BackdoorCompleted
            or ServerPortOpened
            or AnalyzeCompleted)
        {
            RequestReload();
        }
    }

    protected override async Task LoadCoreAsync(long expectedGeneration, IGame runtime)
    {
        var overview = await Session.QueryAsync(new GetNetworkOverviewQuery()).ConfigureAwait(false);
        PostLoad(expectedGeneration, runtime, () => ApplyLoadedMap(overview));
    }

    protected override void ApplyView(GameView view)
    {
        var currentServer = view.Player.CurrentServer;
        var discoveredCount = view.Player.DiscoveredServerCount;
        var canConnect = view.Unlocks.Unlocked.Contains(UnlockIds.NetworkConnect, StringComparer.Ordinal);

        if (hasConnectCapability != canConnect)
        {
            hasConnectCapability = canConnect;
            UpdateConnectState();
        }

        var shouldReload = currentServer != lastKnownCurrentServer || discoveredCount != lastKnownDiscoveredCount;
        lastKnownCurrentServer = currentServer;
        lastKnownDiscoveredCount = discoveredCount;
        if (shouldReload)
            RequestReload();
    }

    private void ResetPageState()
    {
        ClearLoadedState();
        SearchText = string.Empty;
        FilterReachable = false;
        FilterRoot = false;
        FilterBackdoor = false;
        FilterPortsReady = false;
        SortIndex = 0;
        IsListView = false;
        ViewportLocation = default;
        ViewportZoom = 1.0;
        IsCameraTouched = false;
        NewHostCount = 0;
        CentrePoint = default;
        CentreNode = null;
        knownServerIds = [];
        stableRanks = [];
        selectionInitialized = false;
        suppressCameraTouch = false;
        worldLoaded = false;
        ShowZeroDiscoveredState = false;
        CancelDetailsLoad();
        SetPageStatus(string.Empty);
        SetContextStatus(string.Empty);
    }

    private void ClearLoadedState()
    {
        currentServerNode = null;
        nodesById = [];
        AllServers.Clear();
        VisibleServers.Clear();
        Connections.Clear();
        trayDecorator.IsVisible = false;
        MiniMapNodes = [];
        MiniMapEdges = [];
        SearchNoMatch = false;
        SelectedServer = null;
        knownServerIds = [];
        worldLoaded = false;
        HasServers = false;
        HasVisibleServers = false;
        ShowZeroMatchState = false;
        ShowZeroDiscoveredState = false;
        CountsText = string.Empty;
        VisibleCountText = string.Empty;
        RefreshSelectionState();
    }

    private void ApplyLoadedMap(NetworkOverviewQueryResult map)
    {
        if (map.Servers.IsDefaultOrEmpty)
        {
            ClearLoadedState();
            ShowZeroDiscoveredState = true;
            SetPageStatus(NoServersDiscoveredMessage);
            return;
        }

        var view = Session.Current;
        var wasLoaded = worldLoaded;
        var servers = map.Servers;
        var topology = NetworkTopology.Create(servers);

        var currentId = servers.FirstOrDefault(server => server.IsCurrent)?.ServerId
            ?? servers.FirstOrDefault(server => string.Equals(server.Hostname, view.Player.CurrentServer, StringComparison.OrdinalIgnoreCase))?.ServerId
            ?? servers[0].ServerId;
        var paths = topology.ShortestPathsFrom(currentId);

        var authoredHomeId = servers
            .FirstOrDefault(server => string.Equals(server.Hostname, view.Player.HomeServer, StringComparison.OrdinalIgnoreCase))
            ?.ServerId;
        var homeId = authoredHomeId ?? servers[0].ServerId;
        var layout = topology.ComputeLayout(homeId, stableRanks);
        foreach (var (id, rank) in layout.Ranks)
            stableRanks[id] = rank;

        var previousSelectedId = SelectedServer?.ServerId;
        var isFirstLoad = knownServerIds.Count == 0;

        var newNodesById = new Dictionary<ServerId, NetworkMapNodeViewModel>();
        var nodes = new List<NetworkMapNodeViewModel>(servers.Length);
        foreach (var server in servers)
        {
            var position = layout.Positions[server.ServerId];
            var node = new NetworkMapNodeViewModel(
                server.ServerId,
                server.Hostname,
                position.X,
                position.Y,
                server.ServerId == currentId,
                authoredHomeId == server.ServerId,
                server.HasRootAccess,
                server.HasBackdoor,
                server.OpenedPortCount,
                server.RequiredPortCount,
                paths.HopsTo(server.ServerId),
                server.CanConnect)
            {
                LayerIndex = layout.LayerById[server.ServerId],
                IsNew = !isFirstLoad && !knownServerIds.Contains(server.ServerId),
            };
            newNodesById[server.ServerId] = node;
            nodes.Add(node);
        }

        foreach (var node in nodes)
        {
            node.Neighbours = topology.NeighbourIds(node.ServerId)
                .Select(id => newNodesById[id])
                .OrderBy(neighbour => neighbour.Hostname, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            node.PathFromCurrent = paths.PathTo(node.ServerId).Select(id => newNodesById[id]).ToArray();
        }

        currentServerNode = newNodesById[currentId];
        nodesById = newNodesById;
        knownServerIds = newNodesById.Keys.ToHashSet();

        AllServers.Clear();
        foreach (var node in nodes)
            AllServers.Add(node);

        Connections.Clear();
        foreach (var node in nodes)
        {
            foreach (var neighbourId in topology.NeighbourIds(node.ServerId)
                         .OrderBy(id => newNodesById[id].Hostname, StringComparer.OrdinalIgnoreCase))
            {
                if (node.ServerId.Value.CompareTo(neighbourId.Value) >= 0)
                    continue;
                var neighbour = newNodesById[neighbourId];
                // Orient the bezier from the left/upper node to the right/lower one.
                var (source, target) = CompareForEdge(node, neighbour) <= 0 ? (node, neighbour) : (neighbour, node);
                Connections.Add(new NetworkMapConnectionViewModel
                {
                    FromId = node.ServerId,
                    ToId = neighbourId,
                    Source = source.OutputConnector,
                    Target = target.InputConnector,
                });
            }
        }

        trayDecorator.Location = new NetworkMapPoint(layout.Tray.X, layout.Tray.Y);
        trayDecorator.Width = layout.Tray.Width;
        trayDecorator.Height = layout.Tray.Height;
        trayDecorator.IsVisible = layout.Tray.Width > 0;

        HasServers = true;
        ShowZeroDiscoveredState = false;
        CountsText = $"{nodes.Count} discovered · {nodes.Count(node => node.HasRootAccess)} rooted · {nodes.Count(node => node.HasBackdoor)} backdoored";

        // Re-resolve the selection by Id; on the first load of an activation
        // (or if the selected server vanished) fall back to the current server.
        var resolved = previousSelectedId is { } previousId
            ? newNodesById.GetValueOrDefault(previousId)
            : null;
        if (resolved is null && (!selectionInitialized || previousSelectedId is not null))
            resolved = currentServerNode;
        selectionInitialized = true;
        var selectionChanged = !ReferenceEquals(SelectedServer, resolved);
        SelectedServer = resolved;
        if (!selectionChanged)
            RefreshSelectionState();

        RebuildVisibleServers();
        BuildMiniMap(nodes);

        // Auto-fit only while untouched, and only when the world is new or grew;
        // otherwise leave the camera exactly where the player left it.
        var newNodeCount = nodes.Count(node => node.IsNew);
        if (!wasLoaded || newNodeCount > 0)
        {
            if (!IsCameraTouched)
                FitRequest++;
            else
                NewHostCount += newNodeCount;
        }
        worldLoaded = true;

        if (Status == NoServersDiscoveredMessage)
            SetPageStatus(string.Empty);
        SetContextStatus($"{map.DiscoveredServerCount} discovered servers. Current location is highlighted.");
    }

    private NetworkMapFilter CreateFilter() => new(
        SearchText, FilterReachable, FilterRoot, FilterBackdoor, FilterPortsReady, SortMode);

    private void RebuildVisibleServers()
    {
        VisibleServers.Clear();
        foreach (var node in CreateFilter().Apply(AllServers))
            VisibleServers.Add(node);

        HasVisibleServers = VisibleServers.Count > 0;
        ShowZeroMatchState = HasServers && !HasVisibleServers;
        VisibleCountText = $"Showing {VisibleServers.Count} of {AllServers.Count}";
        UpdateSearchNoMatch();
        UpdateShowInspectorPlaceholder();
    }

    /// <summary>
    /// Scales the home-anchored graph layout into the inspector mini-map box.
    /// The layout is anchored at home (not the current server) so the inset
    /// stays geographically stable while travelling.
    /// </summary>
    private void BuildMiniMap(IReadOnlyList<NetworkMapNodeViewModel> nodes)
    {
        var targetWidth = MiniMapWidth;
        const double targetHeight = 180;
        const double margin = 10;

        var minX = nodes.Min(node => node.X);
        var minY = nodes.Min(node => node.Y);
        var worldWidth = Math.Max(1, nodes.Max(node => node.X + node.NodeWidth) - minX);
        var worldHeight = Math.Max(1, nodes.Max(node => node.Y + node.NodeHeight) - minY);
        var scale = Math.Min((targetWidth - margin * 2) / worldWidth, (targetHeight - margin * 2) / worldHeight);
        MiniMapHeight = worldHeight * scale + margin * 2;

        NetworkMapPoint CentreOf(NetworkMapNodeViewModel node) => new(
            margin + (node.X + node.NodeWidth / 2 - minX) * scale,
            margin + (node.Y + node.NodeHeight / 2 - minY) * scale);

        MiniMapNodes = nodes.Select(node =>
        {
            var centre = CentreOf(node);
            return new NetworkMapMiniMapNodeViewModel
            {
                Source = node,
                DotLeft = centre.X - 5,
                DotTop = centre.Y - 5,
            };
        }).ToArray();

        MiniMapEdges = Connections.Select(connection =>
        {
            var from = CentreOf(nodesById[connection.FromId]);
            var to = CentreOf(nodesById[connection.ToId]);
            return new NetworkMapMiniMapEdgeViewModel
            {
                Connection = connection,
                X1 = from.X,
                Y1 = from.Y,
                X2 = to.X,
                Y2 = to.Y,
            };
        }).ToArray();
    }

    private void RefreshSelectionState()
    {
        foreach (var node in AllServers)
            node.IsSelected = SelectedServer is not null && node.ServerId == SelectedServer.ServerId;

        InspectorServer = SelectedServer ?? currentServerNode;

        var pathIds = SelectedServer?.PathFromCurrent;
        var pathPairs = new HashSet<(ServerId, ServerId)>();
        if (pathIds is { Count: > 1 })
        {
            for (var index = 0; index < pathIds.Count - 1; index++)
            {
                var a = pathIds[index].ServerId;
                var b = pathIds[index + 1].ServerId;
                pathPairs.Add(a.Value.CompareTo(b.Value) < 0 ? (a, b) : (b, a));
            }
        }

        foreach (var connection in Connections)
            connection.IsPath = pathPairs.Contains((connection.FromId, connection.ToId));

        UpdateDimming();
        UpdateConnectState();
        UpdateSelectionStatus();
        UpdateShowInspectorPlaceholder();
        RequestDetailsLoad(InspectorServer?.Hostname);
    }

    private void RequestDetailsLoad(string? hostname)
    {
        var version = Interlocked.Increment(ref detailsRequest);
        ResetDetails();

        if (!IsActive || string.IsNullOrWhiteSpace(hostname))
            return;

        IsDetailsLoading = true;
        DetailsStatusText = "Loading server details…";
        var runtime = Session.Active;
        _ = LoadDetailsAsync(runtime, hostname, version);
    }

    private void CancelDetailsLoad()
    {
        Interlocked.Increment(ref detailsRequest);
        ResetDetails();
    }

    private void ResetDetails()
    {
        HasDetails = false;
        IsDetailsLoading = false;
        DetailsStatusText = string.Empty;
        DetailsMoneyText = string.Empty;
        DetailsSecurityText = string.Empty;
        DetailsRequiredHackingLevelText = string.Empty;
        DetailsDifficultyText = string.Empty;
        DetailsGrowthText = string.Empty;
        DetailsRamText = string.Empty;
        DetailsSupportedPortsText = string.Empty;
        DetailsOpenPortsText = string.Empty;
        DetailsRequiredPortsText = string.Empty;
        DetailsRootText = string.Empty;
        DetailsBackdoorText = string.Empty;
        DetailsNeighboursText = string.Empty;
    }

    private async Task LoadDetailsAsync(IGame runtime, string hostname, long version)
    {
        ServerDetailsQueryResult? details;
        string? error = null;
        try
        {
            details = await runtime.QueryAsync(new GetServerDetailsQuery(hostname)).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            details = null;
            error = exception.Message;
        }

        Dispatcher.Post(() =>
        {
            if (!IsActive
                || Interlocked.Read(ref detailsRequest) != version
                || !ReferenceEquals(runtime, Session.Active)
                || !string.Equals(InspectorServer?.Hostname, hostname, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            IsDetailsLoading = false;
            if (details is null)
            {
                HasDetails = false;
                DetailsStatusText = error ?? "Server details are unavailable.";
                return;
            }

            ApplyDetails(details);
        });
    }

    private void ApplyDetails(ServerDetailsQueryResult details)
    {
        HasDetails = true;
        DetailsStatusText = string.Empty;
        DetailsMoneyText = string.Create(
            CultureInfo.InvariantCulture,
            $"${details.Money:N2} / ${details.MaximumMoney:N2}");
        DetailsSecurityText = string.Create(
            CultureInfo.InvariantCulture,
            $"{details.Security:0.##} / {details.MinimumSecurity:0.##}");
        DetailsRequiredHackingLevelText = details.RequiredHackingLevel.ToString(CultureInfo.InvariantCulture);
        DetailsDifficultyText = details.BaseDifficulty.ToString("0.##", CultureInfo.InvariantCulture);
        DetailsGrowthText = details.GrowthParameter.ToString("0.##", CultureInfo.InvariantCulture);
        DetailsRamText = string.Create(CultureInfo.InvariantCulture, $"{details.RamGb:0.##} GB");
        DetailsSupportedPortsText = FormatPorts(details.SupportedPorts);
        DetailsOpenPortsText = FormatPorts(details.OpenPorts);
        DetailsRequiredPortsText = details.RequiredPorts.ToString(CultureInfo.InvariantCulture);
        DetailsRootText = details.HasRootAccess ? "Root access" : "No root";
        DetailsBackdoorText = details.HasBackdoor ? "Backdoor installed" : "No backdoor";
        DetailsNeighboursText = details.ConnectedDiscoveredServers.IsDefaultOrEmpty
            ? "—"
            : string.Join(", ", details.ConnectedDiscoveredServers);
    }

    private static string FormatPorts(IReadOnlyList<ServerPort> ports) =>
        ports.Count == 0
            ? "—"
            : string.Join(", ", ports.Select(port => port.ToString().ToUpperInvariant()));

    private void UpdateDimming()
    {
        var filter = CreateFilter();
        HashSet<ServerId>? pathIds = SelectedServer?.PathFromCurrent is { Count: > 0 } path
            ? path.Select(node => node.ServerId).ToHashSet()
            : null;

        foreach (var node in AllServers)
        {
            var searchDimmed = !filter.MatchesSearch(node.Hostname);
            var selectionDimmed = pathIds is not null && !pathIds.Contains(node.ServerId);
            node.IsDimmed = searchDimmed || selectionDimmed;
        }

        foreach (var connection in Connections)
        {
            var from = nodesById.GetValueOrDefault(connection.FromId);
            var to = nodesById.GetValueOrDefault(connection.ToId);
            var searchDimmed = filter.HasSearch && from is not null && to is not null
                && !filter.MatchesSearch(from.Hostname)
                && !filter.MatchesSearch(to.Hostname);
            var selectionDimmed = pathIds is not null && !connection.IsPath;
            connection.IsDimmed = searchDimmed || selectionDimmed;
        }
    }

    private void UpdateConnectState()
    {
        var selected = SelectedServer;
        var current = currentServerNode;

        if (selected is null)
        {
            CanConnect = false;
            ConnectReason = "Select a server to connect.";
            return;
        }

        if (selected.IsCurrent)
        {
            CanConnect = false;
            ConnectReason = "You are already here.";
            return;
        }

        if (!hasConnectCapability)
        {
            CanConnect = false;
            ConnectReason = "Requires network.connect.";
            return;
        }

        // Core decides whether Connect is accepted (CanConnect); this only explains why.
        if (selected.CanConnect)
        {
            CanConnect = true;
            ConnectReason = selected.HasBackdoor
                ? "Has a backdoor — Connect works from anywhere."
                : $"Adjacent to {current?.Hostname}.";
            return;
        }

        CanConnect = false;
        ConnectReason = selected.HopsFromCurrent is null
            ? $"No discovered path from {current?.Hostname}."
            : $"Not adjacent to {current?.Hostname} and no backdoor — travel via {selected.PathFromCurrent[1].Hostname} first.";
    }

    private void UpdateSelectionStatus()
    {
        var inspector = InspectorServer;
        if (inspector is null)
        {
            SelectionStatus = string.Empty;
            return;
        }

        var currentName = currentServerNode?.Hostname ?? "current server";
        var where = inspector.IsCurrent
            ? "you are here"
            : inspector.HopsFromCurrent is null
                ? $"no route from {currentName}"
                : inspector.HopsFromCurrent == 1
                    ? $"1 hop from {currentName}"
                    : $"{inspector.HopsFromCurrent} hops from {currentName}";
        var view = IsListView ? "Recon List" : "Tactical Graph";
        var label = SelectedServer is null
            ? $"{inspector.Hostname} (current)"
            : $"{inspector.Hostname} selected";
        SelectionStatus = $"{label} · {where}{(inspector.IsHome ? " · home" : string.Empty)} · {view}";
    }

    private void UpdateShowInspectorPlaceholder() =>
        ShowInspectorPlaceholder = InspectorServer is null
            || (IsListView && HasServers && !HasVisibleServers);

    private void UpdateSearchNoMatch()
    {
        var filter = CreateFilter();
        // In the list the zero-match overlay already explains the state.
        SearchNoMatch = filter.HasSearch && !IsListView
            && !AllServers.Any(node => filter.MatchesSearch(node.Hostname));
    }

    private static int CompareForEdge(NetworkMapNodeViewModel left, NetworkMapNodeViewModel right)
    {
        var layerCompare = LayerSortKey(left).CompareTo(LayerSortKey(right));
        if (layerCompare != 0)
            return layerCompare;
        var yCompare = left.Y.CompareTo(right.Y);
        if (yCompare != 0)
            return yCompare;
        return string.Compare(left.Hostname, right.Hostname, StringComparison.OrdinalIgnoreCase);
    }

    private static int LayerSortKey(NetworkMapNodeViewModel node) =>
        node.LayerIndex < 0 ? int.MaxValue : node.LayerIndex;
}
