using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nodify.Interactivity;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace NullByte.ViewModels.Workspace;

/// <summary>Sort orders offered by the Recon List view.</summary>
public enum NetworkMapSortMode
{
    Distance,
    Name,
    RootFirst,
    BackdoorFirst,
    PortsReadyFirst,
    MostNeighbours,
}

/// <summary>
/// Presentation model for the Network Map page. Loads its topology only while
/// visible (see <see cref="GamePageViewModelBase.Activate"/>); the lightweight availability check used
/// for the workspace menu entry point queries the program catalog only.
/// Graph structure and layout come from <see cref="NetworkTopology"/>, the Recon List search/filter/sort
/// from <see cref="NetworkMapFilter"/>, and whether Connect is accepted from Core
/// (<see cref="NetworkServerSummaryView.CanConnect"/>); this class owns the view state: selection,
/// camera, node locations and the editor gestures. The graph surface is a read-only Nodify editor:
/// the view owns only pointer capture and focus movement.
/// </summary>
public partial class NetworkMapPageViewModel : GamePageViewModelBase
{
    /// <summary>Program whose ownership unlocks the page (the availability gate).</summary>
    private const string NetworkMapProgramId = "network-map";

    private readonly NetworkMapTrayDecoratorViewModel trayDecorator = new();
    private int lastKnownDiscoveredCount = -1;
    private bool selectionInitialized;
    private bool suppressCameraTouch;
    private bool worldLoaded;
    private HashSet<Guid> knownServerIds = [];
    private Dictionary<Guid, int> stableRanks = [];
    private Dictionary<Guid, NetworkMapNodeViewModel> nodesById = [];
    private NetworkMapNodeViewModel? currentServerNode;

    public NetworkMapPageViewModel(IGameSession session) : base(session)
    {
        Status = "Network topology unavailable.";
        Decorators.Add(trayDecorator);
    }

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

    /// <summary>Read-only editor gestures: navigation only, no node/connection editing.</summary>
    public EditorGestures Gestures { get; } = CreateReadOnlyGestures();

    [ObservableProperty]
    public partial bool IsUnlocked { get; set; }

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
    public partial Point ViewportLocation { get; set; }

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
    public partial Point CentrePoint { get; set; }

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

    protected override bool ObservesEvents => true;

    /// <summary>
    /// Reloads the map when the page is visible. When it is not, only the
    /// ownership check behind <see cref="IsUnlocked"/> is refreshed, so menu
    /// availability stays current without loading topology for a hidden page.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (!IsActive)
        {
            await RefreshAvailabilityAsync();
            return;
        }

        await RunCoalescedAsync(LoadMapAsync);
    }

    /// <summary>Queries only program ownership; used to gate the workspace menu entry.</summary>
    public async Task<bool> RefreshAvailabilityAsync()
    {
        var game = Session.Current;
        try
        {
            var catalog = await Session.Queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            var unlocked = catalog.Any(program => program.Id == NetworkMapProgramId && program.IsOwned);
            await Dispatcher.InvokeAsync(() =>
            {
                if (!IsDisposed && ReferenceEquals(game, Session.Current))
                    IsUnlocked = unlocked;
            });
            return ReferenceEquals(game, Session.Current) ? unlocked : IsUnlocked;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            System.Diagnostics.Trace.TraceError("Could not check network map availability: {0}", exception);
            return IsUnlocked;
        }
    }

    /// <summary>Raised by the top-bar Back action; the shell returns to the suspended origin page.</summary>
    public event Action? ReturnRequested;

    [RelayCommand]
    private void ReturnToPreviousPage() => ReturnRequested?.Invoke();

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

        if (node.IsNew) node.IsNew = false;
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
        if (currentServerNode is not { } current) return;
        CentreOnNode(current);
    }

    /// <summary>Asks the view to centre the graph camera on a server (search-to-locate).</summary>
    public void CentreOnNode(NetworkMapNodeViewModel node)
    {
        CentreNode = node;
        CentrePoint = new Point(node.X + node.NodeWidth / 2, node.Y + node.NodeHeight / 2);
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
        if (target is null || !CanConnect) return;

        var result = await SubmitUiAsync(
            new ConnectCommand(target.Hostname),
            "The active game changed before the connection completed.");
        if (result is null) return;

        Status = result.IsSuccess
            ? $"Connected to {result.Value!.Hostname}."
            : result.Message ?? "Connection rejected.";
    }

    /// <summary>
    /// Graph keyboard navigation: moves the selection to the best adjacent
    /// server in the given direction (nearest layer/position first).
    /// Returns false when no neighbour lies that way.
    /// </summary>
    public bool TrySelectNeighbourByKeyboard(Key direction, NetworkMapNodeViewModel? reference = null)
    {
        var origin = reference ?? SelectedServer ?? currentServerNode;
        if (origin is null) return false;

        var candidates = direction switch
        {
            Key.Right => origin.Neighbours
                .Where(candidate => candidate.X > origin.X + 1)
                .OrderBy(candidate => candidate.X)
                .ThenBy(candidate => Math.Abs(candidate.Y - origin.Y))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            Key.Left => origin.Neighbours
                .Where(candidate => candidate.X < origin.X - 1)
                .OrderByDescending(candidate => candidate.X)
                .ThenBy(candidate => Math.Abs(candidate.Y - origin.Y))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            Key.Down => origin.Neighbours
                .Where(candidate => candidate.Y > origin.Y + 1)
                .OrderBy(candidate => candidate.Y)
                .ThenBy(candidate => Math.Abs(candidate.X - origin.X))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            Key.Up => origin.Neighbours
                .Where(candidate => candidate.Y < origin.Y - 1)
                .OrderByDescending(candidate => candidate.Y)
                .ThenBy(candidate => Math.Abs(candidate.X - origin.X))
                .ThenBy(candidate => candidate.Hostname, StringComparer.OrdinalIgnoreCase),
            _ => Enumerable.Empty<NetworkMapNodeViewModel>(),
        };

        var target = candidates.FirstOrDefault();
        if (target is null) return false;
        SelectServerCommand.Execute(target);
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

    partial void OnIsUnlockedChanged(bool value) => UpdateZeroDiscoveredState();

    partial void OnHasServersChanged(bool value) => UpdateZeroDiscoveredState();

    private void UpdateZeroDiscoveredState() => ShowZeroDiscoveredState = IsUnlocked && !HasServers;

    private void UpdateSearchNoMatch()
    {
        var filter = CreateFilter();
        // In the list the zero-match overlay already explains the state.
        SearchNoMatch = filter.HasSearch && !IsListView
            && !AllServers.Any(node => filter.MatchesSearch(node.Hostname));
    }

    partial void OnViewportLocationChanged(Point value)
    {
        if (worldLoaded && !suppressCameraTouch) IsCameraTouched = true;
    }

    partial void OnViewportZoomChanged(double value)
    {
        if (worldLoaded && !suppressCameraTouch) IsCameraTouched = true;
    }

    partial void OnNewHostCountChanged(int value) => OnPropertyChanged(nameof(ShowNewHosts));

    private async Task LoadMapAsync(IGame game)
    {
        try
        {
            var queries = Session.Queries;
            var catalog = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            var unlocked = catalog.Any(program => program.Id == NetworkMapProgramId && program.IsOwned);
            var map = await queries.QueryAsync(new GetNetworkOverviewQuery()).ConfigureAwait(false);
            var profile = await queries.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);

            await ApplyAsync(game, () =>
            {
                IsUnlocked = unlocked;

                if (!unlocked)
                {
                    ClearLoadedState();
                    Status = "Purchase Network Map Software on the Dark Web to access this page.";
                    return;
                }

                if (map.DiscoveredServers.IsDefaultOrEmpty)
                {
                    ClearLoadedState();
                    Status = "No servers have been discovered — use `scan` from a connected server.";
                    return;
                }

                ApplyLoadedMap(map, profile);
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            await ApplyAsync(game, () => Status = exception.Message);
        }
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
        CountsText = string.Empty;
        VisibleCountText = string.Empty;
        RefreshSelectionState();
    }

    private void ApplyLoadedMap(NetworkOverviewView map, PlayerProfileView profile)
    {
        var wasLoaded = worldLoaded;
        var servers = map.DiscoveredServers;
        var byId = servers.ToDictionary(server => server.Id);
        var topology = NetworkTopology.Create(servers);

        var currentId = servers.FirstOrDefault(server => server.IsCurrent)?.Id
            ?? (profile.CurrentServerId is { } profileCurrent && byId.ContainsKey(profileCurrent)
                ? profileCurrent
                : servers[0].Id);
        var paths = topology.ShortestPathsFrom(currentId);

        var authoredHomeId = profile.HomeServerId is { } authoredHome && byId.ContainsKey(authoredHome)
            ? authoredHome
            : (Guid?)null;
        var homeId = authoredHomeId ?? servers[0].Id;
        var layout = topology.ComputeLayout(homeId, stableRanks);
        foreach (var (id, rank) in layout.Ranks)
            stableRanks[id] = rank;

        var previousSelectedId = SelectedServer?.Id;
        var isFirstLoad = knownServerIds.Count == 0;

        var newNodesById = new Dictionary<Guid, NetworkMapNodeViewModel>();
        var nodes = new List<NetworkMapNodeViewModel>(servers.Length);
        foreach (var server in servers)
        {
            var position = layout.Positions[server.Id];
            var node = new NetworkMapNodeViewModel(
                server.Id,
                server.Hostname,
                position.X,
                position.Y,
                server.Id == currentId,
                authoredHomeId == server.Id,
                server.HasRootAccess,
                server.HasBackdoor,
                server.OpenedPortCount,
                server.RequiredPortCount,
                paths.HopsTo(server.Id))
            {
                LayerIndex = layout.LayerById[server.Id],
                CanConnect = server.CanConnect,
                IsNew = !isFirstLoad && !knownServerIds.Contains(server.Id),
            };
            newNodesById[server.Id] = node;
            nodes.Add(node);
        }

        foreach (var node in nodes)
        {
            node.Neighbours = topology.NeighbourIds(node.Id)
                .Select(id => newNodesById[id])
                .OrderBy(neighbour => neighbour.Hostname, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            node.PathFromCurrent = paths.PathTo(node.Id).Select(id => newNodesById[id]).ToArray();
        }

        currentServerNode = newNodesById[currentId];
        nodesById = newNodesById;
        knownServerIds = newNodesById.Keys.ToHashSet();

        AllServers.Clear();
        foreach (var node in nodes) AllServers.Add(node);

        Connections.Clear();
        foreach (var node in nodes)
        {
            foreach (var neighbourId in topology.NeighbourIds(node.Id))
            {
                if (node.Id.CompareTo(neighbourId) >= 0) continue;
                var neighbour = newNodesById[neighbourId];
                // Orient the bezier from the left/upper node to the right/lower one.
                var (source, target) = CompareForEdge(node, neighbour) <= 0 ? (node, neighbour) : (neighbour, node);
                Connections.Add(new NetworkMapConnectionViewModel
                {
                    FromId = node.Id,
                    ToId = neighbourId,
                    Source = source.OutputConnector,
                    Target = target.InputConnector,
                });
            }
        }

        trayDecorator.Location = new Point(layout.Tray.X, layout.Tray.Y);
        trayDecorator.Width = layout.Tray.Width;
        trayDecorator.Height = layout.Tray.Height;
        trayDecorator.IsVisible = layout.Tray.Width > 0;

        HasServers = true;
        CountsText = $"{nodes.Count} discovered · {nodes.Count(node => node.HasRootAccess)} rooted · {nodes.Count(node => node.HasBackdoor)} backdoored";

        // Re-resolve the selection by Id; on the first load of an activation
        // (or if the selected server vanished) fall back to the current server.
        var resolved = previousSelectedId is { } previousId
            ? newNodesById.GetValueOrDefault(previousId)
            : null;
        if (resolved is null && (!selectionInitialized || previousSelectedId is not null))
            resolved = currentServerNode;
        selectionInitialized = true;
        SelectedServer = resolved;

        RebuildVisibleServers();
        BuildMiniMap(nodes);

        // Auto-fit only while untouched, and only when the world is new or grew;
        // otherwise leave the camera exactly where the player left it.
        var newNodeCount = nodes.Count(node => node.IsNew);
        if (!wasLoaded || newNodeCount > 0)
        {
            if (!IsCameraTouched) FitRequest++;
            else NewHostCount += newNodeCount;
        }
        worldLoaded = true;

        Status = $"{map.DiscoveredServerCount} discovered servers. Current location is highlighted.";
    }

    private NetworkMapFilter CreateFilter() => new(
        SearchText, FilterReachable, FilterRoot, FilterBackdoor, FilterPortsReady, SortMode);

    private void RebuildVisibleServers()
    {
        VisibleServers.Clear();
        foreach (var node in CreateFilter().Apply(AllServers)) VisibleServers.Add(node);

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

        Point CentreOf(NetworkMapNodeViewModel node) => new(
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
            node.IsSelected = SelectedServer is not null && node.Id == SelectedServer.Id;

        InspectorServer = SelectedServer ?? currentServerNode;

        var pathIds = SelectedServer?.PathFromCurrent;
        var pathPairs = new HashSet<(Guid, Guid)>();
        if (pathIds is { Count: > 1 })
        {
            for (var index = 0; index < pathIds.Count - 1; index++)
            {
                var a = pathIds[index].Id;
                var b = pathIds[index + 1].Id;
                pathPairs.Add(a.CompareTo(b) < 0 ? (a, b) : (b, a));
            }
        }

        foreach (var connection in Connections)
            connection.IsPath = pathPairs.Contains((connection.FromId, connection.ToId));

        UpdateDimming();
        UpdateConnectState();
        UpdateSelectionStatus();
        UpdateShowInspectorPlaceholder();
    }

    private void UpdateDimming()
    {
        var filter = CreateFilter();
        HashSet<Guid>? pathIds = SelectedServer?.PathFromCurrent is { Count: > 0 } path
            ? path.Select(node => node.Id).ToHashSet()
            : null;

        foreach (var node in AllServers)
        {
            var searchDimmed = !filter.MatchesSearch(node.Hostname);
            var selectionDimmed = pathIds is not null && !pathIds.Contains(node.Id);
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

    private void RequestRefresh() => _ = RefreshAsync();

    protected override void OnActivating()
    {
        selectionInitialized = false;
        suppressCameraTouch = false;
        worldLoaded = false;
        IsCameraTouched = false;
        NewHostCount = 0;
        // The first view of an activation is not a change; OnGameBound requests the initial load.
        lastKnownDiscoveredCount = Session.Current.Current.DiscoveredServerCount;
    }

    protected override void OnGameBound(IGame game)
    {
        lastKnownDiscoveredCount = game.Current.DiscoveredServerCount;
        RequestRefresh();
    }

    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);
        if (!IsActive) return;
        if (view.DiscoveredServerCount == lastKnownDiscoveredCount) return;
        lastKnownDiscoveredCount = view.DiscoveredServerCount;
        RequestRefresh();
    }

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is PlayerLocationChangedEvent)
            RequestRefresh();
    }

    private static int CompareForEdge(NetworkMapNodeViewModel left, NetworkMapNodeViewModel right)
    {
        var layerCompare = LayerSortKey(left).CompareTo(LayerSortKey(right));
        if (layerCompare != 0) return layerCompare;
        var yCompare = left.Y.CompareTo(right.Y);
        if (yCompare != 0) return yCompare;
        return string.Compare(left.Hostname, right.Hostname, StringComparison.OrdinalIgnoreCase);
    }

    private static int LayerSortKey(NetworkMapNodeViewModel node) =>
        node.LayerIndex < 0 ? int.MaxValue : node.LayerIndex;

    /// <summary>
    /// Read-only gesture set for the graph editor: panning (right/middle/Space)
    /// and Ctrl+wheel zoom remain, every editing action is unbound, and
    /// selection/keyboard semantics stay in the view model via the view.
    /// </summary>
    private static EditorGestures CreateReadOnlyGestures()
    {
        var gestures = new EditorGestures();
        gestures.Editor.Selection.Unbind();
        gestures.Editor.SelectAll.Unbind();
        gestures.Editor.Cutting.Unbind();
        gestures.Editor.PushItems.Unbind();
        gestures.Editor.Keyboard.NavigateSelection.Unbind();
        gestures.Editor.Keyboard.ToggleSelected.Unbind();
        gestures.Editor.Keyboard.DragSelection.Unbind();
        gestures.Editor.Keyboard.DeselectAll.Unbind();
        gestures.Editor.Keyboard.Pan.Unbind();
        gestures.ItemContainer.Selection.Unbind();
        gestures.ItemContainer.Drag.Unbind();
        gestures.Connection.Disconnect.Unbind();
        gestures.Connection.Split.Unbind();
        gestures.Connection.Selection.Unbind();
        gestures.Connector.Connect.Unbind();
        gestures.Connector.Disconnect.Unbind();
        gestures.Editor.Pan.Value = new AnyGesture(
            new Nodify.Interactivity.MouseGesture(MouseAction.RightClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.MiddleClick),
            new Nodify.Interactivity.MouseGesture(MouseAction.LeftClick, Key.Space));
        gestures.Editor.ZoomModifierKey = ModifierKeys.Control;
        return gestures;
    }
}

/// <summary>
/// One discovered server in the map. Positions and derivations are computed
/// by <see cref="NetworkMapPageViewModel"/> on each load; instances are
/// recreated per load and the selection is re-resolved by <see cref="Id"/>.
/// </summary>
public partial class NetworkMapNodeViewModel : ObservableObject
{
    private const double NodeWidthValue = 190;
    private const double NodeHeightValue = 78;

    public NetworkMapNodeViewModel(
        Guid id,
        string hostname,
        double x,
        double y,
        bool isCurrent,
        bool isHome,
        bool hasRootAccess,
        bool hasBackdoor,
        int openedPortCount,
        int requiredPortCount,
        int? hopsFromCurrent)
    {
        Id = id;
        Hostname = hostname;
        X = x;
        Y = y;
        IsCurrent = isCurrent;
        IsHome = isHome;
        HasRootAccess = hasRootAccess;
        HasBackdoor = hasBackdoor;
        OpenedPortCount = openedPortCount;
        RequiredPortCount = requiredPortCount;
        HopsFromCurrent = hopsFromCurrent;

        PortPips = [.. Enumerable.Range(0, requiredPortCount).Select(index => index < openedPortCount)];
        PortsDisplay = requiredPortCount == 0 ? "—" : $"{openedPortCount}/{requiredPortCount}";
        PipsText = requiredPortCount == 0
            ? string.Empty
            : string.Concat(Enumerable.Repeat("●", Math.Min(openedPortCount, requiredPortCount))
                .Concat(Enumerable.Repeat("○", Math.Max(0, requiredPortCount - openedPortCount))));
        HopsDisplay = hopsFromCurrent?.ToString() ?? "—";
        AutomationName =
            $"{hostname}{(isCurrent ? ", current server" : string.Empty)}{(isHome ? ", home server" : string.Empty)}, " +
            $"{(hasRootAccess ? "root access" : "no root")}, " +
            $"{(hasBackdoor ? "backdoor" : "no backdoor")}, " +
            $"{openedPortCount} of {requiredPortCount} ports, " +
            (hopsFromCurrent is { } hops
                ? $"{hops} {(hops == 1 ? "hop" : "hops")} from current server"
                : "no route from current server");
    }

    public Guid Id { get; }

    public string Hostname { get; }

    public double X { get; }

    public double Y { get; }

    public bool IsCurrent { get; }

    /// <summary>True only for the authored home server, when it has been discovered.</summary>
    public bool IsHome { get; }

    public bool HasRootAccess { get; }

    public bool HasBackdoor { get; }

    public int OpenedPortCount { get; }

    public int RequiredPortCount { get; }

    /// <summary>Hops from the current server over discovered links; null when unreachable.</summary>
    public int? HopsFromCurrent { get; }

    /// <summary>BFS layer from home; -1 when the server is unreachable from home (tray).</summary>
    public int LayerIndex { get; init; } = -1;

    /// <summary>Core's answer to whether a Connect to this server would be accepted right now.</summary>
    public bool CanConnect { get; init; }

    public bool IsInTray => LayerIndex < 0;

    public Point LocationPoint => new(X, Y);

    public double NodeWidth => NodeWidthValue;

    public double NodeHeight => NodeHeightValue;

    /// <summary>Left-edge anchor for incoming bezier edges (invisible in the node template).</summary>
    public NetworkMapConnectorViewModel InputConnector { get; } = new();

    /// <summary>Right-edge anchor for outgoing bezier edges (invisible in the node template).</summary>
    public NetworkMapConnectorViewModel OutputConnector { get; } = new();

    public IReadOnlyList<NetworkMapNodeViewModel> Neighbours { get; internal set; } = [];

    /// <summary>Shortest path current → this server (inclusive); empty when unreachable.</summary>
    public IReadOnlyList<NetworkMapNodeViewModel> PathFromCurrent { get; internal set; } = [];

    public IReadOnlyList<bool> PortPips { get; }

    /// <summary>Ports-ready only when at least one port is required and all are open; 0/0 is never ready.</summary>
    public bool IsPortsReady => RequiredPortCount > 0 && OpenedPortCount >= RequiredPortCount;

    public string PortsDisplay { get; }

    public string PipsText { get; }

    public string HopsDisplay { get; }

    public string HopsText => HopsFromCurrent is null
        ? "no route"
        : HopsFromCurrent == 0
            ? "you are here"
            : HopsFromCurrent == 1
                ? "1 hop"
                : $"{HopsFromCurrent} hops";

    public string AutomationName { get; }

    public string StatusText =>
        (IsCurrent ? "current · " : string.Empty) +
        (HasRootAccess ? "root" : "no root") + " · " +
        (HasBackdoor ? "backdoor" : "no backdoor");

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }

    /// <summary>True for servers first seen on the latest refresh, until selected or refreshed again.</summary>
    [ObservableProperty]
    public partial bool IsNew { get; set; }
}

/// <summary>One dot in the inspector mini-map, positioned in mini-map coordinates.</summary>
public sealed class NetworkMapMiniMapNodeViewModel
{
    public required NetworkMapNodeViewModel Source { get; init; }

    public required double DotLeft { get; init; }

    public required double DotTop { get; init; }
}

/// <summary>One scaled edge in the inspector mini-map.</summary>
public sealed class NetworkMapMiniMapEdgeViewModel
{
    public required NetworkMapConnectionViewModel Connection { get; init; }

    public required double X1 { get; init; }

    public required double Y1 { get; init; }

    public required double X2 { get; init; }

    public required double Y2 { get; init; }
}

/// <summary>Anchor holder for one node edge point; the connector element reports its centre here.</summary>
public partial class NetworkMapConnectorViewModel : ObservableObject
{
    [ObservableProperty]
    public partial Point Anchor { get; set; }

    public bool IsConnected => true;
}

public partial class NetworkMapConnectionViewModel : ObservableObject
{
    public required Guid FromId { get; init; }

    public required Guid ToId { get; init; }

    public required NetworkMapConnectorViewModel Source { get; init; }

    public required NetworkMapConnectorViewModel Target { get; init; }

    /// <summary>True when this link lies on the shortest path from the current server to the selection.</summary>
    [ObservableProperty]
    public partial bool IsPath { get; set; }

    [ObservableProperty]
    public partial bool IsDimmed { get; set; }
}

/// <summary>Dashed tray outline in graph coordinates; hidden when every server is reachable from home.</summary>
public partial class NetworkMapTrayDecoratorViewModel : ObservableObject
{
    [ObservableProperty]
    public partial Point Location { get; set; }

    [ObservableProperty]
    public partial double Width { get; set; }

    [ObservableProperty]
    public partial double Height { get; set; }

    [ObservableProperty]
    public partial bool IsVisible { get; set; }
}
