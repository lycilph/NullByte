using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Nodify.Interactivity;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Input;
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
/// All derived data (hops, shortest paths, neighbours, Connect eligibility,
/// layered layout and camera state) is computed here from the immutable DTOs;
/// Core remains the authority. The graph surface is a read-only Nodify editor:
/// this view model owns node locations and the editor gestures, the view owns
/// only pointer capture and focus movement.
/// </summary>
public partial class NetworkMapPageViewModel : ObservableObject, IDisposable
{
    private const double LayerSpacing = 300;
    private const double LayerPitchY = 150;
    private const double TrayPitchX = 214;
    private const double TrayPitchY = 92;
    private const double WorldTop = 70;

    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private readonly NetworkMapTrayDecoratorViewModel trayDecorator = new();
    private IDisposable? gameSubscription;
    private IGame? subscribedGame;
    private volatile bool isActive;
    private int lastKnownDiscoveredCount = -1;
    private int refreshRunning;
    private int refreshRequested;
    private int disposed;
    private bool selectionInitialized;
    private bool suppressCameraTouch;
    private bool worldLoaded;
    private HashSet<Guid> knownServerIds = [];
    private Dictionary<Guid, int> stableRanks = [];
    private Dictionary<Guid, NetworkMapNodeViewModel> nodesById = [];
    private NetworkMapNodeViewModel? currentServerNode;

    public NetworkMapPageViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        Decorators.Add(trayDecorator);
        session.Changed += OnSessionChanged;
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
    public partial string Status { get; set; } = "Network topology unavailable.";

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

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
        selectionInitialized = false;
        suppressCameraTouch = false;
        worldLoaded = false;
        IsCameraTouched = false;
        NewHostCount = 0;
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
        var query = SearchText?.Trim() ?? string.Empty;
        // In the list the zero-match overlay already explains the state.
        SearchNoMatch = query.Length > 0 && !IsListView
            && !AllServers.Any(node => node.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase));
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
        var adjacency = BuildAdjacency(servers, byId);

        var currentId = servers.FirstOrDefault(server => server.IsCurrent)?.Id
            ?? (profile.CurrentServerId is { } profileCurrent && byId.ContainsKey(profileCurrent)
                ? profileCurrent
                : servers[0].Id);
        var (distances, predecessors) = BreadthFirst(adjacency, servers.ToDictionary(server => server.Id, server => server.Hostname), currentId);

        var authoredHomeId = profile.HomeServerId is { } authoredHome && byId.ContainsKey(authoredHome)
            ? authoredHome
            : (Guid?)null;
        var homeId = authoredHomeId ?? servers[0].Id;
        var layout = ComputeLayout(servers, adjacency, homeId);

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
                distances.TryGetValue(server.Id, out var hopCount) ? hopCount : (int?)null)
            {
                LayerIndex = layout.LayerById[server.Id],
                IsNew = !isFirstLoad && !knownServerIds.Contains(server.Id),
            };
            newNodesById[server.Id] = node;
            nodes.Add(node);
        }

        foreach (var node in nodes)
        {
            node.Neighbours = adjacency[node.Id]
                .Select(id => newNodesById[id])
                .OrderBy(neighbour => neighbour.Hostname, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            node.PathFromCurrent = BuildPath(newNodesById, predecessors, distances, currentId, node.Id);
        }

        currentServerNode = newNodesById[currentId];
        nodesById = newNodesById;
        knownServerIds = newNodesById.Keys.ToHashSet();

        AllServers.Clear();
        foreach (var node in nodes) AllServers.Add(node);

        Connections.Clear();
        foreach (var node in nodes)
        {
            foreach (var neighbourId in adjacency[node.Id])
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

        trayDecorator.Location = new Point(layout.TrayBounds.X, layout.TrayBounds.Y);
        trayDecorator.Width = layout.TrayBounds.Width;
        trayDecorator.Height = layout.TrayBounds.Height;
        trayDecorator.IsVisible = layout.TrayBounds.Width > 0;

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

        foreach (var connection in Connections)
        {
            var from = nodesById.GetValueOrDefault(connection.FromId);
            var to = nodesById.GetValueOrDefault(connection.ToId);
            var searchDimmed = hasSearch && from is not null && to is not null
                && !from.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase)
                && !to.Hostname.Contains(query, StringComparison.OrdinalIgnoreCase);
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
        var view = IsListView ? "Recon List" : "Tactical Graph";
        var label = SelectedServer is null
            ? $"{inspector.Hostname} (current)"
            : $"{inspector.Hostname} selected";
        SelectionStatus = $"{label} · {where}{(inspector.IsHome ? " · home" : string.Empty)} · {view}";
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

    private sealed record LayoutResult(
        Dictionary<Guid, (double X, double Y)> Positions,
        Dictionary<Guid, int> LayerById,
        Rect TrayBounds);

    /// <summary>
    /// Layered layout: BFS depth from home is the horizontal layer, ordering
    /// within a layer is refined by barycentre sweeps starting from the ranks
    /// retained across refreshes (so an unchanged topology never reshuffles),
    /// and servers with no path from home go to a tray below the layers.
    /// </summary>
    private LayoutResult ComputeLayout(
        IReadOnlyList<NetworkServerSummaryView> servers,
        Dictionary<Guid, HashSet<Guid>> adjacency,
        Guid homeId)
    {
        var hostnames = servers.ToDictionary(server => server.Id, server => server.Hostname);
        var (depths, _) = BreadthFirst(adjacency, hostnames, homeId);

        var layers = depths
            .GroupBy(pair => pair.Value)
            .OrderBy(group => group.Key)
            .Select(group => group.Select(pair => pair.Key).ToList())
            .ToList();
        var maxDepth = layers.Count - 1;
        var maxLayerCount = layers.Count == 0 ? 0 : layers.Max(layer => layer.Count);

        // Initial order: previously ranked servers keep their relative order;
        // new servers append by hostname and are placed by the sweeps below.
        foreach (var layer in layers)
        {
            var known = layer
                .Where(id => stableRanks.ContainsKey(id))
                .OrderBy(id => stableRanks[id])
                .ThenBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase)
                .ToList();
            var unknown = layer
                .Where(id => !stableRanks.ContainsKey(id))
                .OrderBy(id => hostnames[id], StringComparer.OrdinalIgnoreCase)
                .ToList();
            layer.Clear();
            layer.AddRange(known);
            layer.AddRange(unknown);
        }

        for (var round = 0; round < 2; round++)
        {
            for (var layerIndex = 1; layerIndex < layers.Count; layerIndex++)
                ReorderByBarycentre(layers[layerIndex], layers[layerIndex - 1], adjacency, hostnames);
            for (var layerIndex = layers.Count - 2; layerIndex >= 0; layerIndex--)
                ReorderByBarycentre(layers[layerIndex], layers[layerIndex + 1], adjacency, hostnames);
        }

        var positions = new Dictionary<Guid, (double X, double Y)>();
        var layerById = new Dictionary<Guid, int>();
        for (var layerIndex = 0; layerIndex < layers.Count; layerIndex++)
        {
            var layer = layers[layerIndex];
            var startY = WorldTop + (maxLayerCount - layer.Count) * LayerPitchY / 2.0;
            for (var index = 0; index < layer.Count; index++)
            {
                var id = layer[index];
                positions[id] = (80 + layerIndex * LayerSpacing, startY + index * LayerPitchY);
                layerById[id] = layerIndex;
                stableRanks[id] = index;
            }
        }

        var trayIds = servers
            .Where(server => !depths.ContainsKey(server.Id))
            .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
            .Select(server => server.Id)
            .ToList();
        var trayBounds = new Rect();
        if (trayIds.Count > 0)
        {
            var layerAreaWidth = Math.Max(800, (maxDepth + 1) * LayerSpacing);
            var columns = Math.Max(1, (int)(layerAreaWidth / TrayPitchX));
            var rows = (int)Math.Ceiling(trayIds.Count / (double)columns);
            var trayX = 64;
            var trayY = WorldTop + maxLayerCount * LayerPitchY + 40;
            trayBounds = new Rect(trayX, trayY, columns * TrayPitchX + 32, 40 + rows * TrayPitchY + 16);

            for (var index = 0; index < trayIds.Count; index++)
            {
                var column = index % columns;
                var row = index / columns;
                positions[trayIds[index]] = (trayX + 16 + column * TrayPitchX, trayY + 36 + row * TrayPitchY);
                layerById[trayIds[index]] = -1;
            }
        }

        return new LayoutResult(positions, layerById, trayBounds);
    }

    private static void ReorderByBarycentre(
        List<Guid> layer,
        List<Guid> referenceLayer,
        Dictionary<Guid, HashSet<Guid>> adjacency,
        IReadOnlyDictionary<Guid, string> hostnames)
    {
        if (layer.Count < 2) return;

        var referenceIndex = referenceLayer
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);
        var currentIndex = layer
            .Select((id, index) => (id, index))
            .ToDictionary(pair => pair.id, pair => pair.index);

        var keys = new Dictionary<Guid, double>();
        foreach (var id in layer)
        {
            var neighbourIndices = adjacency[id]
                .Where(referenceIndex.ContainsKey)
                .Select(id2 => referenceIndex[id2])
                .OrderBy(index => index)
                .ToList();
            keys[id] = neighbourIndices.Count == 0
                ? currentIndex[id]
                : neighbourIndices.Count % 2 == 1
                    ? neighbourIndices[neighbourIndices.Count / 2]
                    : (neighbourIndices[neighbourIndices.Count / 2 - 1] + neighbourIndices[neighbourIndices.Count / 2]) / 2.0;
        }

        layer.Sort((a, b) =>
        {
            var byKey = keys[a].CompareTo(keys[b]);
            if (byKey != 0) return byKey;
            var byCurrent = currentIndex[a].CompareTo(currentIndex[b]);
            if (byCurrent != 0) return byCurrent;
            return string.Compare(hostnames[a], hostnames[b], StringComparison.OrdinalIgnoreCase);
        });
    }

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
