using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class NetworkCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public async Task ScanConnectAndHome_ApplyDiscoveryAndLocationRules()
    {
        var (state, home, target, leaf) = CreateNetworkState();
        var registry = new CommandHandlerRegistry();
        registry.Register<ScanCommand, ScanResult>(new ScanCommandHandler());
        registry.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());
        registry.Register<HomeCommand, HomeResult>(new HomeCommandHandler());
        await using var game = new Game(state, registry, AllowAllActorPolicy.Instance, queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var initialProfile = await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken);
        var initialNetwork = await game.QueryAsync(new GetNetworkOverviewQuery(), TestContext.Current.CancellationToken);
        Assert.Equal(home.Id.Value, initialProfile.HomeServerId);
        Assert.Equal(home.Id.Value, initialProfile.CurrentServerId);
        Assert.Equal(new[] { home.Id.Value }, initialProfile.DiscoveredServerIds);
        Assert.Single(initialNetwork.DiscoveredServers);

        var scanHome = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(scanHome.IsSuccess);
        Assert.Equal(home.Hostname, scanHome.Value!.SourceHostname);
        Assert.Equal(new[] { target.Hostname }, scanHome.Value.ConnectedHostnames);
        var afterHomeScan = await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken);
        var networkAfterHomeScan = await game.QueryAsync(new GetNetworkOverviewQuery(), TestContext.Current.CancellationToken);
        Assert.Contains(target.Id.Value, afterHomeScan.DiscoveredServerIds);
        Assert.DoesNotContain(leaf.Id.Value, afterHomeScan.DiscoveredServerIds);
        Assert.Equal(2, networkAfterHomeScan.DiscoveredServerCount);
        Assert.Contains(target.Id.Value, networkAfterHomeScan.DiscoveredServers
            .Single(server => server.Id == home.Id.Value).ConnectedDiscoveredServerIds);

        var connectTarget = await game.SubmitAsync(new ConnectCommand(target.Hostname), Terminal, TestContext.Current.CancellationToken);
        Assert.True(connectTarget.IsSuccess);
        Assert.Equal(target.Id.Value, (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).CurrentServerId);

        var scanTarget = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(scanTarget.IsSuccess);
        Assert.Contains(leaf.Hostname, scanTarget.Value!.ConnectedHostnames);
        Assert.Contains(leaf.Id.Value, (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).DiscoveredServerIds);

        var connectLeaf = await game.SubmitAsync(new ConnectCommand(leaf.Hostname), Terminal, TestContext.Current.CancellationToken);
        Assert.True(connectLeaf.IsSuccess);
        Assert.Equal(leaf.Id.Value, (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).CurrentServerId);

        var homeResult = await game.SubmitAsync(new HomeCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(homeResult.IsSuccess);
        Assert.Equal(home.Hostname, homeResult.Value!.Hostname);
        Assert.Equal(home.Id.Value, (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).CurrentServerId);
    }

    [Fact]
    public async Task Connect_DiscoveredButNonAdjacentServer_IsRejected()
    {
        var (state, home, _, leaf) = CreateNetworkState();
        state.Player.DiscoverServer(leaf.Id);
        var registry = new CommandHandlerRegistry();
        registry.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());
        await using var game = new Game(state, registry, AllowAllActorPolicy.Instance, queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(new ConnectCommand(leaf.Hostname), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-adjacent", result.Code);
        Assert.Equal(home.Id.Value, (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).CurrentServerId);
    }


    [Fact]
    public async Task Connect_BackdooredDiscoveredServer_AllowsDirectConnectionFromAnywhere()
    {
        var (state, home, _, target) = CreateNetworkState();
        state.Player.DiscoverServer(target.Id);
        target.InstallBackdoor();
        var registry = new CommandHandlerRegistry();
        registry.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());
        await using var game = new Game(
            state, registry, AllowAllActorPolicy.Instance,
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new ConnectCommand(target.Hostname), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(target.Hostname, result.Value!.Hostname);
        Assert.Equal(target.Id.Value,
            (await game.QueryAsync(new GetPlayerProfileQuery(), TestContext.Current.CancellationToken)).CurrentServerId);
    }

    private static GameQueryHandlerRegistry CreateQueryHandlers()
    {
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        return queries;
    }

    private static (GameState State, Server Home, Server Target, Server Leaf) CreateNetworkState()
    {
        var home = CreateServer("home");
        var target = CreateServer("target");
        var leaf = CreateServer("leaf");
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        network.AddServer(leaf);
        network.Connect(home.Id, target.Id);
        network.Connect(target.Id, leaf.Id);
        return (new GameState(new Player(0, home.Id), network, DateTimeOffset.UtcNow), home, target, leaf);
    }

    private static Server CreateServer(string hostname) =>
        new(new ServerId(Guid.NewGuid()), hostname, 100, 1_000, 1, 1, 8);
}

public sealed class AnalyzeCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnalyzeCommand_CompletesAfterFixedDuration_AndReturnsServerDetails(bool hasBackdoor)
    {
        var timeProvider = new ManualTimeProvider();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var target = new Server(
            new ServerId(Guid.NewGuid()), "target", 250, 1_000, 1, 1.25, 16, false,
            hasBackdoor: hasBackdoor,
            ports: [ServerPort.Ssh, ServerPort.Ftp, ServerPort.Smtp],
            requiredPorts: 2,
            openedPorts: [ServerPort.Ssh]);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        var player = new Player(0, home.Id);
        player.DiscoverServer(target.Id);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        var analyzeDuration = TimeSpan.FromSeconds(2);
        var registry = new CommandHandlerRegistry();
        registry.Register<AnalyzeCommand, AnalyzeResult>(new AnalyzeCommandHandler());
        registry.Register<PingCommand, int>(new PingHandler());
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: analyzeDuration, timeProvider: timeProvider), activityCatalog: ActivityCatalog.Empty);

        var analysisTask = game.SubmitAsync(new AnalyzeCommand("target"), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        Assert.Equal("analyze", Assert.Single(game.Current.Operations).Type);
        Assert.Equal(analyzeDuration, game.Current.Operations[0].Duration);

        timeProvider.Advance(analyzeDuration);
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);

        var result = await analysisTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("target", result.Value!.Hostname);
        Assert.Equal(hasBackdoor, result.Value.HasBackdoor);
        Assert.Equal(2, result.Value.RequiredPorts);
        Assert.Equal(
            [
                new AnalyzePortStatus(ServerPort.Ssh, true),
                new AnalyzePortStatus(ServerPort.Ftp, false),
                new AnalyzePortStatus(ServerPort.Smtp, false)
            ],
            result.Value.Ports);
        Assert.Equal(250m, result.Value.Money);
        Assert.Equal(1_000m, result.Value.MaximumMoney);
        Assert.Equal(1.25, result.Value.Security);
        Assert.Equal(16, result.Value.RamGb);
    }

    [Fact]
    public async Task AnalyzeCommand_UndiscoveredTarget_IsRejectedWithoutStartingOperation()
    {
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var target = new Server(new ServerId(Guid.NewGuid()), "target", 0, 0, 1, 1, 8);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        var registry = new CommandHandlerRegistry();
        registry.Register<AnalyzeCommand, AnalyzeResult>(new AnalyzeCommandHandler());
        await using var game = new Game(
            new GameState(new Player(0, home.Id), network, DateTimeOffset.UtcNow),
            registry,
            AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(new AnalyzeCommand("target"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-discovered", result.Code);
        Assert.Empty(game.Current.Operations);
    }

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(PingCommand command, GameState state, CommandContext context) =>
            CommandResult<int>.Success(1);
    }
}
