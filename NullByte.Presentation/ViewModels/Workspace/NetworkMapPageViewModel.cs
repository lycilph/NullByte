using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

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
/// visible (see <see cref="Activate"/>); the lightweight availability check used
/// for the workspace menu entry point queries the program catalog only.
/// All derived data (hops, shortest paths, neighbours, Connect eligibility) is
/// computed here from the immutable DTOs; Core remains the authority.
/// </summary>
public partial class NetworkMapPageViewModel : ObservableObject, IDisposable
{
    private const double LayerSpacing = 300;
    private const double NodeSpacing = 180;
    private const double NodeCenterX = 110;
    private const double NodeCenterY = 65;

    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private IGame? subscribedGame;
    private volatile bool isActive;
    private int lastKnownDiscoveredCount = -1;
    private int refreshRunning;
    private int refreshRequested;
    private int disposed;
    private bool selectionInitialized;
    private HashSet<Guid> knownServerIds = [];
    private NetworkMapNodeViewModel? currentServerNode;

    public NetworkMapPageViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    /// <summary>Every discovered server, in DTO order. Drives counts and the graph.</summary>
    public ObservableCollection<NetworkMapNodeViewModel> AllServers { get; } = [];

    /// <summary>Search/filter/sort projection of <see cref="AllServers"/> for the Recon List.</summary>
    public ObservableCollection<NetworkMapNodeViewModel> VisibleServers { get; } = [];

    public ObservableCollection<NetworkMapConnectionViewModel> Connections { get; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = "Network topology unavailable.";

    [ObservableProperty]
    public partial bool IsUnlocked { get; set; }

    [ObservableProperty]
    public partial double CanvasWidth { get; set; } = 500;

    [ObservableProperty]
    public partial double CanvasHeight { get; set; } = 300;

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

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
        selectionInitialized = false;
        SubscribeToGame(session.Current);
    }

    public void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        gameSubscription?.Dispose();
        gameSubscription = null;
        subscribedGame = null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        isActive = false;
        gameSubscription?.Dispose();
        gameSubscription = null;
        subscribedGame = null;
    }

    /// <summary>
    /// Reloads the map when the page is visible. When it is not, only the
    /// ownership check behind <see cref="IsUnlocked"/> is refreshed, so menu
    /// availability stays current without loading topology for a hidden page.
    /// </summary>
    public async Task RefreshAsync()
    {
        if (!isActive)
        {
            await RefreshAvailabilityAsync();
            return;
        }

        Volatile.Write(ref refreshRequested, 1);
        while (Volatile.Read(ref refreshRequested) == 1)
        {
            if (Interlocked.CompareExchange(ref refreshRunning, 1, 0) != 0) return;

            try
            {
                while (Interlocked.Exchange(ref refreshRequested, 0) == 1)
                {
                    if (Volatile.Read(ref disposed) != 0 || !isActive) break;
                    await LoadMapAsync();
                }
            }
            finally
            {
                Volatile.Write(ref refreshRunning, 0);
            }
        }
    }

    /// <summary>Queries only program ownership; used to gate the workspace menu entry.</summary>
    public async Task<bool> RefreshAvailabilityAsync()
    {
        var game = session.Current;
        if (game is not IGameQueries queries) return IsUnlocked;

        try
        {
            var catalog = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            var unlocked = catalog.Any(program => program.Id == "network-map" && program.IsOwned);
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) == 0 && ReferenceEquals(game, session.Current))
                    IsUnlocked = unlocked;
            });
            return ReferenceEquals(game, session.Current) ? unlocked : IsUnlocked;
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            System.Diagnostics.Trace.TraceError("Could not check network map availability: {0}", exception);
            return IsUnlocked;
        }
    }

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

        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new ConnectCommand(target.Hostname), new Actor(ActorKind.Ui, string.Empty));
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;
            Status = result.IsSuccess
                ? $"Connected to {result.Value!.Hostname}."
                : result.Message ?? "Connection rejected.";
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            System.Diagnostics.Trace.TraceError("Network map connect failed: {0}", exception);
            if (Volatile.Read(ref disposed) == 0 && ReferenceEquals(game, session.Current))
                Status = exception.Message;
        }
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

    partial void OnIsListViewChanged(bool value) => UpdateShowInspectorPlaceholder();

    private async Task LoadMapAsync()
    {
        var game = session.Current;
        if (game is not IGameQueries queries)
            return;

        try
        {
            var catalog = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            var unlocked = catalog.Any(program => program.Id == "network-map" && program.IsOwned);
            var map = await queries.QueryAsync(new GetNetworkOverviewQuery()).ConfigureAwait(false);
            var profile = await queries.QueryAsync(new GetPlayerProfileQuery()).ConfigureAwait(false);
            if (!ReferenceEquals(game, session.Current))
                return;

            await dispatcher.InvokeAsync(() =>
            {
                if (!CanApply(game)) return;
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
                    CanvasWidth = 500;
                    CanvasHeight = 300;
                    Status = "No servers have been discovered — use `scan` from a connected server.";
                    return;
                }

                ApplyLoadedMap(map, profile);
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            await dispatcher.InvokeAsync(() =>
            {
                if (CanApply(game)) Status = exception.Message;
            });
        }
    }

    private void ClearLoadedState()
    {
        currentServerNode = null;
        AllServers.Clear();
        VisibleServers.Clear();
        Connections.Clear();
        SelectedServer = null;
        knownServerIds = [];
        HasServers = false;
        HasVisibleServers = false;
        CountsText = string.Empty;
        VisibleCountText = string.Empty;
        RefreshSelectionState();
    }

    private void ApplyLoadedMap(NetworkOverviewView map, PlayerProfileView profile)
    {
        var servers = map.DiscoveredServers;
        var byId = servers.ToDictionary(server => server.Id);
        var adjacency = BuildAdjacency(servers, byId);

        var currentId = servers.FirstOrDefault(server => server.IsCurrent)?.Id
            ?? (profile.CurrentServerId is { } profileCurrent && byId.ContainsKey(profileCurrent)
                ? profileCurrent
                : servers[0].Id);
        var (distances, predecessors) = BreadthFirst(adjacency, servers.ToDictionary(server => server.Id, server => server.Hostname), currentId);

        var positions = CalculatePositions(map, profile.HomeServerId);
        var previousSelectedId = SelectedServer?.Id;
        var isFirstLoad = knownServerIds.Count == 0;

        var nodesById = new Dictionary<Guid, NetworkMapNodeViewModel>();
        var nodes = new List<NetworkMapNodeViewModel>(servers.Length);
        foreach (var server in servers)
        {
            var position = positions[server.Id];
            var node = new NetworkMapNodeViewModel(
                server.Id,
                server.Hostname,
                position.X,
                position.Y,
                server.Id == currentId,
                server.HasRootAccess,
                server.HasBackdoor,
                server.OpenedPortCount,
                server.RequiredPortCount,
                distances.TryGetValue(server.Id, out var hopCount) ? hopCount : (int?)null)
            {
                IsNew = !isFirstLoad && !knownServerIds.Contains(server.Id),
            };
            nodesById[server.Id] = node;
            nodes.Add(node);
        }

        foreach (var node in nodes)
        {
            node.Neighbours = adjacency[node.Id]
                .Select(id => nodesById[id])
                .OrderBy(neighbour => neighbour.Hostname, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            node.PathFromCurrent = BuildPath(nodesById, predecessors, distances, currentId, node.Id);
        }

        currentServerNode = nodesById[currentId];
        knownServerIds = nodesById.Keys.ToHashSet();

        AllServers.Clear();
        foreach (var node in nodes) AllServers.Add(node);

        Connections.Clear();
        foreach (var node in nodes)
        {
            foreach (var neighbourId in adjacency[node.Id])
            {
                if (node.Id.CompareTo(neighbourId) >= 0) continue;
                var neighbour = nodesById[neighbourId];
                Connections.Add(new NetworkMapConnectionViewModel
                {
                    FromId = node.Id,
                    ToId = neighbourId,
                    X1 = node.X + NodeCenterX,
                    Y1 = node.Y + NodeCenterY,
                    X2 = neighbour.X + NodeCenterX,
                    Y2 = neighbour.Y + NodeCenterY,
                });
            }
        }

        CanvasWidth = positions.Values.Max(position => position.X) + 300;
        CanvasHeight = Math.Max(300, positions.Values.Max(position => position.Y) + 200);
        HasServers = true;
        CountsText = $"{nodes.Count} discovered · {nodes.Count(node => node.HasRootAccess)} rooted · {nodes.Count(node => node.HasBackdoor)} backdoored";

        // Re-resolve the selection by Id; on the first load of an activation
        // (or if the selected server vanished) fall back to the current server.
        var resolved = previousSelectedId is { } previousId
            ? nodesById.GetValueOrDefault(previousId)
            : null;
        if (resolved is null && (!selectionInitialized || previousSelectedId is not null))
            resolved = currentServerNode;
        selectionInitialized = true;
        SelectedServer = resolved;

        RebuildVisibleServers();
        Status = $"{map.DiscoveredServerCount} discovered servers. Current location is highlighted.";
    }

    private void RebuildVisibleServers()
    {
        var query = SearchText?.Trim() ?? string.Empty;
        IEnumerable<NetworkMapNodeViewModel> filtered = AllServers;

        if (query.Length > 0)
            filtered = filtered.Where(node => node.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (FilterReachable)
            filtered = filtered.Where(node => node.HopsFromCurrent is not null);
        if (FilterRoot)
            filtered = filtered.Where(node => node.HasRootAccess);
        if (FilterBackdoor)
            filtered = filtered.Where(node => node.HasBackdoor);
        if (FilterPortsReady)
            filtered = filtered.Where(node => node.IsPortsReady);

        filtered = SortMode switch
        {
            NetworkMapSortMode.Name => filtered.OrderBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.RootFirst => filtered
                .OrderBy(node => node.HasRootAccess ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.BackdoorFirst => filtered
                .OrderBy(node => node.HasBackdoor ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.PortsReadyFirst => filtered
                .OrderBy(node => node.IsPortsReady ? 0 : 1)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            NetworkMapSortMode.MostNeighbours => filtered
                .OrderByDescending(node => node.Neighbours.Count)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
            _ => filtered
                .OrderBy(node => node.HopsFromCurrent ?? int.MaxValue)
                .ThenBy(node => node.Hostname, StringComparer.OrdinalIgnoreCase),
        };

        VisibleServers.Clear();
        foreach (var node in filtered) VisibleServers.Add(node);

        HasVisibleServers = VisibleServers.Count > 0;
        VisibleCountText = $"Showing {VisibleServers.Count} of {AllServers.Count}";
        UpdateShowInspectorPlaceholder();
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
        var query = SearchText?.Trim() ?? string.Empty;
        var hasSearch = query.Length > 0;
        HashSet<Guid>? pathIds = SelectedServer?.PathFromCurrent is { Count: > 0 } path
            ? path.Select(node => node.Id).ToHashSet()
            : null;

        foreach (var node in AllServers)
        {
            var searchDimmed = hasSearch && !node.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase);
            var selectionDimmed = pathIds is not null && !pathIds.Contains(node.Id);
            node.IsDimmed = searchDimmed || selectionDimmed;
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

        // Core allows a direct connection to any discovered backdoored server,
        // regardless of adjacency or reachability; eligibility mirrors that.
        if (selected.HasBackdoor)
        {
            CanConnect = true;
            ConnectReason = "Has a backdoor — Connect works from anywhere.";
            return;
        }

        if (current is not null && selected.HopsFromCurrent == 1)
        {
            CanConnect = true;
            ConnectReason = $"Adjacent to {current.Hostname}.";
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
        SelectionStatus = SelectedServer is null
            ? $"{inspector.Hostname} (current) · {where}"
            : $"{inspector.Hostname} selected · {where}";
    }

    private void UpdateShowInspectorPlaceholder() =>
        ShowInspectorPlaceholder = InspectorServer is null
            || (IsListView && HasServers && !HasVisibleServers);

    private bool CanApply(IGame game) =>
        Volatile.Read(ref disposed) == 0 && isActive && ReferenceEquals(game, session.Current);

    private void RequestRefresh() => _ = RefreshAsync();

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (dispatcher.CheckAccess()) SubscribeToGame(game);
        else _ = dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(session.Current, game)) SubscribeToGame(game);
        });
    }

    private void SubscribeToGame(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive || !ReferenceEquals(game, session.Current)) return;
        if (ReferenceEquals(subscribedGame, game) && gameSubscription is not null) return;

        gameSubscription?.Dispose();
        subscribedGame = game;
        lastKnownDiscoveredCount = game.Current.DiscoveredServerCount;
        var context = new DispatcherSynchronizationContext(dispatcher);
        var views = game.Views
            .ObserveOn(context)
            .Subscribe(OnViewChanged, error => System.Diagnostics.Trace.TraceError("Network map view stream failed: {0}", error));
        var locationChanges = game.Events
            .OfType<PlayerLocationChangedEvent>()
            .ObserveOn(context)
            .Subscribe(_ => RequestRefresh(), error => System.Diagnostics.Trace.TraceError("Network map event stream failed: {0}", error));
        gameSubscription = new System.Reactive.Disposables.CompositeDisposable(views, locationChanges);
        RequestRefresh();
    }

    private void OnViewChanged(GameDynamicView view)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (view.DiscoveredServerCount == lastKnownDiscoveredCount) return;
        lastKnownDiscoveredCount = view.DiscoveredServerCount;
        RequestRefresh();
    }

    /// <summary>
    /// Defensively symmetrised adjacency: a link listed from either side
    /// connects both nodes. Only discovered-to-discovered links are kept.
    /// </summary>
    private static Dictionary<Guid, HashSet<Guid>> BuildAdjacency(
        IReadOnlyList<NetworkServerSummaryView> servers,
        IReadOnlyDictionary<Guid, NetworkServerSummaryView> byId)
    {
        var adjacency = servers.ToDictionary(server => server.Id, _ => new HashSet<Guid>());
        foreach (var server in servers)
        {
            foreach (var connectedId in server.ConnectedDiscoveredServerIds)
            {
                if (!byId.ContainsKey(connectedId) || connectedId == server.Id) continue;
                adjacency[server.Id].Add(connectedId);
                adjacency[connectedId].Add(server.Id);
            }
        }

        return adjacency;
    }

    private static (Dictionary<Guid, int> Distances, Dictionary<Guid, Guid> Predecessors) BreadthFirst(
        Dictionary<Guid, HashSet<Guid>> adjacency,
        IReadOnlyDictionary<Guid, string> hostnames,
        Guid rootId)
    {
        var distances = new Dictionary<Guid, int> { [rootId] = 0 };
        var predecessors = new Dictionary<Guid, Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(rootId);

        while (queue.TryDequeue(out var currentId))
        {
            // Hostname order keeps predecessor choices deterministic across loads.
            foreach (var neighbourId in adjacency[currentId].OrderBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase))
            {
                if (distances.ContainsKey(neighbourId)) continue;
                distances[neighbourId] = distances[currentId] + 1;
                predecessors[neighbourId] = currentId;
                queue.Enqueue(neighbourId);
            }
        }

        return (distances, predecessors);
    }

    private static NetworkMapNodeViewModel[] BuildPath(
        IReadOnlyDictionary<Guid, NetworkMapNodeViewModel> nodesById,
        Dictionary<Guid, Guid> predecessors,
        Dictionary<Guid, int> distances,
        Guid currentId,
        Guid targetId)
    {
        if (!distances.ContainsKey(targetId)) return [];
        if (targetId == currentId) return [nodesById[currentId]];

        var path = new List<NetworkMapNodeViewModel>();
        var cursor = targetId;
        while (true)
        {
            path.Add(nodesById[cursor]);
            if (cursor == currentId) break;
            cursor = predecessors[cursor];
        }

        path.Reverse();
        return path.ToArray();
    }

    private static Dictionary<Guid, (double X, double Y)> CalculatePositions(
        NetworkOverviewView map,
        Guid? homeServerId)
    {
        var servers = map.DiscoveredServers.ToDictionary(server => server.Id);
        var depths = new Dictionary<Guid, int>();
        var rootId = homeServerId is { } home && servers.ContainsKey(home)
            ? home
            : map.DiscoveredServers[0].Id;

        var queue = new Queue<Guid>();
        depths[rootId] = 0;
        queue.Enqueue(rootId);

        while (queue.TryDequeue(out var currentId))
        {
            var current = servers[currentId];
            foreach (var connectedId in current.ConnectedDiscoveredServerIds)
            {
                if (depths.ContainsKey(connectedId) || !servers.ContainsKey(connectedId))
                    continue;

                depths[connectedId] = depths[currentId] + 1;
                queue.Enqueue(connectedId);
            }
        }

        var nextDepth = depths.Values.DefaultIfEmpty(-1).Max() + 1;
        foreach (var server in map.DiscoveredServers.Where(server => !depths.ContainsKey(server.Id)))
            depths[server.Id] = nextDepth;

        var positions = new Dictionary<Guid, (double X, double Y)>();
        foreach (var layer in map.DiscoveredServers.GroupBy(server => depths[server.Id]).OrderBy(layer => layer.Key))
        {
            var orderedServers = layer.OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase).ToArray();
            for (var index = 0; index < orderedServers.Length; index++)
                positions[orderedServers[index].Id] = (80 + layer.Key * LayerSpacing, 70 + index * NodeSpacing);
        }

        return positions;
    }
}

/// <summary>
/// One discovered server in the map. Positions and derivations are computed
/// by <see cref="NetworkMapPageViewModel"/> on each load; instances are
/// recreated per load and the selection is re-resolved by <see cref="Id"/>.
/// </summary>
public partial class NetworkMapNodeViewModel : ObservableObject
{
    public NetworkMapNodeViewModel(
        Guid id,
        string hostname,
        double x,
        double y,
        bool isCurrent,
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
        HasRootAccess = hasRootAccess;
        HasBackdoor = hasBackdoor;
        OpenedPortCount = openedPortCount;
        RequiredPortCount = requiredPortCount;
        HopsFromCurrent = hopsFromCurrent;

        PortPips = [.. Enumerable.Range(0, requiredPortCount).Select(index => index < openedPortCount)];
        PortsDisplay = requiredPortCount == 0 ? "—" : $"{openedPortCount}/{requiredPortCount}";
        PortsText = $"{openedPortCount}/{requiredPortCount} ports";
        PipsText = requiredPortCount == 0
            ? string.Empty
            : string.Concat(
                Enumerable.Repeat("●", Math.Min(openedPortCount, requiredPortCount)),
                Enumerable.Repeat("○", Math.Max(0, requiredPortCount - openedPortCount)));
        HopsDisplay = hopsFromCurrent?.ToString() ?? "—";
        AutomationName =
            $"{hostname}{(isCurrent ? ", current server" : string.Empty)}, " +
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

    public bool HasRootAccess { get; }

    public bool HasBackdoor { get; }

    public int OpenedPortCount { get; }

    public int RequiredPortCount { get; }

    /// <summary>Hops from the current server over discovered links; null when unreachable.</summary>
    public int? HopsFromCurrent { get; }

    public IReadOnlyList<NetworkMapNodeViewModel> Neighbours { get; internal set; } = [];

    /// <summary>Shortest path current → this server (inclusive); empty when unreachable.</summary>
    public IReadOnlyList<NetworkMapNodeViewModel> PathFromCurrent { get; internal set; } = [];

    public IReadOnlyList<bool> PortPips { get; }

    /// <summary>Ports-ready only when at least one port is required and all are open; 0/0 is never ready.</summary>
    public bool IsPortsReady => RequiredPortCount > 0 && OpenedPortCount >= RequiredPortCount;

    public string PortsDisplay { get; }

    public string PortsText { get; }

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

public partial class NetworkMapConnectionViewModel : ObservableObject
{
    public required Guid FromId { get; init; }

    public required Guid ToId { get; init; }

    public required double X1 { get; init; }

    public required double Y1 { get; init; }

    public required double X2 { get; init; }

    public required double Y2 { get; init; }

    /// <summary>True when this link lies on the shortest path from the current server to the selection.</summary>
    [ObservableProperty]
    public partial bool IsPath { get; set; }
}
