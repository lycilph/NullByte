using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation model for the Network Map page. Loads its topology only while
/// visible (see <see cref="Activate"/>); the lightweight availability check used
/// for the workspace menu entry point queries the program catalog only.
/// </summary>
public partial class NetworkMapViewModel : ObservableObject, IDisposable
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

    public NetworkMapViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    public ObservableCollection<NetworkMapNodeViewModel> Servers { get; } = [];
    public ObservableCollection<NetworkMapConnectionViewModel> Connections { get; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = "Network topology unavailable.";

    [ObservableProperty]
    public partial bool IsUnlocked { get; set; }

    [ObservableProperty]
    public partial double CanvasWidth { get; set; } = 500;

    [ObservableProperty]
    public partial double CanvasHeight { get; set; } = 300;

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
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
                Servers.Clear();
                Connections.Clear();
                lastKnownDiscoveredCount = map.DiscoveredServerCount;

                if (!unlocked)
                {
                    Status = "Purchase Network Map Software on the Dark Web to access this page.";
                    return;
                }

                if (map.DiscoveredServers.IsDefaultOrEmpty)
                {
                    CanvasWidth = 500;
                    CanvasHeight = 300;
                    Status = "No servers have been discovered.";
                    return;
                }

                var positions = CalculatePositions(map, profile.HomeServerId);
                foreach (var server in map.DiscoveredServers)
                {
                    var position = positions[server.Id];
                    Servers.Add(new NetworkMapNodeViewModel(
                        server.Hostname,
                        position.X,
                        position.Y,
                        server.IsCurrent,
                        server.HasRootAccess,
                        server.HasBackdoor,
                        $"{server.OpenedPortCount}/{server.RequiredPortCount} ports"));
                }

                foreach (var server in map.DiscoveredServers)
                {
                    foreach (var connectedId in server.ConnectedDiscoveredServerIds)
                    {
                        if (server.Id.CompareTo(connectedId) >= 0 || !positions.TryGetValue(connectedId, out var connectedPosition))
                            continue;

                        var position = positions[server.Id];
                        Connections.Add(new NetworkMapConnectionViewModel(
                            position.X + NodeCenterX,
                            position.Y + NodeCenterY,
                            connectedPosition.X + NodeCenterX,
                            connectedPosition.Y + NodeCenterY));
                    }
                }

                CanvasWidth = positions.Values.Max(position => position.X) + 300;
                CanvasHeight = Math.Max(300, positions.Values.Max(position => position.Y) + 200);
                Status = $"{map.DiscoveredServerCount} discovered servers. Current location is highlighted.";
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

public sealed record NetworkMapNodeViewModel(
    string Hostname,
    double X,
    double Y,
    bool IsCurrent,
    bool HasRootAccess,
    bool HasBackdoor,
    string Ports);

public sealed record NetworkMapConnectionViewModel(double X1, double Y1, double X2, double Y2);
