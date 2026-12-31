using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class NetworkMapTestHost : IDisposable
{
    private readonly List<NetworkServerSummaryQueryResult> servers;
    private readonly List<string> unlocked;

    public NetworkMapTestHost(
        IEnumerable<NetworkServerSummaryQueryResult>? servers = null,
        string currentServer = "n00dles",
        string homeServer = "home",
        IEnumerable<string>? unlocked = null)
    {
        this.servers = servers?.ToList() ?? CreateStandardServers();
        CurrentServer = currentServer;
        HomeServer = homeServer;
        this.unlocked = unlocked?.ToList() ?? [UnlockIds.NetworkMapTool, UnlockIds.NetworkConnect];

        Game = new FakeGame();
        Game.QueryHandler = query => query switch
        {
            GetNetworkOverviewQuery => BuildOverview(),
            GetServerDetailsQuery details => DetailsFor(details.Hostname),
            _ => throw new NotSupportedException(query.GetType().Name)
        };
        Game.AsyncQueryHandler = (query, _) => Task.FromResult(Game.QueryHandler(query));
        Game.Publish(BuildView());
        Session = new GameSession(Game);
    }

    public FakeGame Game { get; }

    public GameSession Session { get; }

    public string CurrentServer { get; private set; }

    public string HomeServer { get; }

    public int OverviewQueryCount { get; private set; }

    public int DetailsQueryCount { get; private set; }

    public List<NetworkServerSummaryQueryResult> Servers => servers;

    public List<string> Unlocked => unlocked;

    public Dictionary<string, ServerDetailsQueryResult?> Details { get; } = new(StringComparer.OrdinalIgnoreCase);

    public static List<NetworkServerSummaryQueryResult> CreateStandardServers() =>
    [
        Server("home", ["n00dles", "joesguns", "sigma-cosmetics"], root: true, opened: 2, required: 2, canConnect: true),
        Server("n00dles", ["home", "foodnstuff", "joesguns"], root: true),
        Server("foodnstuff", ["n00dles", "meridian-bank"], opened: 1, required: 3, canConnect: true),
        Server("joesguns", ["home", "n00dles"], backdoor: true, canConnect: true),
        Server("sigma-cosmetics", ["home"]),
        Server("meridian-bank", ["foodnstuff"], root: true, backdoor: true, opened: 2, required: 2, canConnect: true),
        Server("archive-zero", ["datavault"], backdoor: true, canConnect: true),
        Server("datavault", ["archive-zero"]),
    ];

    public static NetworkServerSummaryQueryResult Server(
        string hostname,
        string[] links,
        bool root = false,
        bool backdoor = false,
        int opened = 0,
        int required = 0,
        bool canConnect = false) =>
        new(new ServerId(Guid.NewGuid()), hostname, [.. links], false, root, backdoor, opened, required, canConnect);

    public NetworkServerSummaryQueryResult AddServer(
        string hostname,
        string[] links,
        bool root = false,
        bool backdoor = false,
        int opened = 0,
        int required = 0,
        bool canConnect = false)
    {
        var server = Server(hostname, links, root, backdoor, opened, required, canConnect);
        servers.Add(server);
        return server;
    }

    public void SetCurrent(string hostname)
    {
        CurrentServer = hostname;
        PublishView();
    }

    public void PublishView() => Game.Publish(BuildView());

    public void PublishEmptyUnlocks()
    {
        unlocked.Clear();
        PublishView();
    }

    public NetworkMapPageViewModel CreatePage(IDispatcher? dispatcher = null) =>
        new(Session, dispatcher ?? new ImmediateDispatcher());

    public NetworkOverviewQueryResult BuildOverview()
    {
        OverviewQueryCount++;
        var current = servers
            .Select(server => server with { IsCurrent = string.Equals(server.Hostname, CurrentServer, StringComparison.OrdinalIgnoreCase) })
            .ToImmutableArray();
        return new NetworkOverviewQueryResult(current.Length, current);
    }

    public GameView BuildView() =>
        FakeGame.CreateView(
            player: new PlayerView(
                0m,
                CurrentServer,
                HomeServer,
                string.Empty,
                1,
                0d,
                DiscoveredServerCount: servers.Count),
            unlocked: [.. unlocked]);

    public void Dispose() => Session.Dispose();

    private ServerDetailsQueryResult? DetailsFor(string hostname)
    {
        DetailsQueryCount++;
        if (Details.TryGetValue(hostname, out var configured))
            return configured;
        var server = servers.FirstOrDefault(entry => string.Equals(entry.Hostname, hostname, StringComparison.OrdinalIgnoreCase));
        if (server is null)
            return null;
        return new ServerDetailsQueryResult(
            server.ServerId,
            server.Hostname,
            25_000m,
            50_000m,
            3d,
            2d,
            4d,
            5,
            1.5d,
            8d,
            server.IsCurrent,
            server.ConnectedDiscoveredServers,
            [],
            [],
            server.RequiredPortCount,
            server.HasRootAccess,
            server.HasBackdoor);
    }
}
