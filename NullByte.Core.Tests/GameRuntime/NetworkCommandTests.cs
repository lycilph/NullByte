using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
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
        await using var game = new Game(state, registry, AllowAllActorPolicy.Instance);

        Assert.Equal(home.Id.ToString(), game.Current.HomeServerId);
        Assert.Equal(home.Id.ToString(), game.Current.CurrentServerId);
        Assert.Equal(new[] { home.Id.ToString() }, game.Current.DiscoveredServerIds);
        Assert.Single(game.Current.Servers);

        var scanHome = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(scanHome.IsSuccess);
        Assert.Equal(home.Hostname, scanHome.Value!.SourceHostname);
        Assert.Equal(new[] { target.Hostname }, scanHome.Value.ConnectedHostnames);
        Assert.Contains(target.Id.ToString(), game.Current.DiscoveredServerIds);
        Assert.DoesNotContain(leaf.Id.ToString(), game.Current.DiscoveredServerIds);
        Assert.Equal(2, game.Current.Servers.Length);
        Assert.Contains(target.Id.ToString(), game.Current.Servers.Single(server => server.Id == home.Id.ToString()).ConnectedServerIds);

        var connectTarget = await game.SubmitAsync(new ConnectCommand(target.Hostname), Terminal, TestContext.Current.CancellationToken);
        Assert.True(connectTarget.IsSuccess);
        Assert.Equal(target.Id.ToString(), game.Current.CurrentServerId);

        var scanTarget = await game.SubmitAsync(new ScanCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(scanTarget.IsSuccess);
        Assert.Contains(leaf.Hostname, scanTarget.Value!.ConnectedHostnames);
        Assert.Contains(leaf.Id.ToString(), game.Current.DiscoveredServerIds);

        var connectLeaf = await game.SubmitAsync(new ConnectCommand(leaf.Hostname), Terminal, TestContext.Current.CancellationToken);
        Assert.True(connectLeaf.IsSuccess);
        Assert.Equal(leaf.Id.ToString(), game.Current.CurrentServerId);

        var homeResult = await game.SubmitAsync(new HomeCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(homeResult.IsSuccess);
        Assert.Equal(home.Hostname, homeResult.Value!.Hostname);
        Assert.Equal(home.Id.ToString(), game.Current.CurrentServerId);
    }

    [Fact]
    public async Task Connect_DiscoveredButNonAdjacentServer_IsRejected()
    {
        var (state, home, _, leaf) = CreateNetworkState();
        state.Player.DiscoverServer(leaf.Id);
        var registry = new CommandHandlerRegistry();
        registry.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());
        await using var game = new Game(state, registry, AllowAllActorPolicy.Instance);

        var result = await game.SubmitAsync(new ConnectCommand(leaf.Hostname), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("server-not-adjacent", result.Code);
        Assert.Equal(home.Id.ToString(), game.Current.CurrentServerId);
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

    [Fact]
    public async Task AnalyzeCommand_CompletesAfterCalculatedDuration_AndReturnsServerDetails()
    {
        var timeProvider = new ManualTimeProvider();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var target = new Server(new ServerId(Guid.NewGuid()), "target", 250, 1_000, 1, 1.25, 16, false);
        var network = new Network();
        network.AddServer(home);
        network.AddServer(target);
        var player = new Player(0, home.Id);
        player.DiscoverServer(target.Id);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var analyzeDuration = formulas.CalculateHackDuration(player, target);
        var registry = new CommandHandlerRegistry();
        registry.Register<AnalyzeCommand, AnalyzeResult>(new AnalyzeCommandHandler(formulas));
        registry.Register<PingCommand, int>(new PingHandler());
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: analyzeDuration, timeProvider: timeProvider));

        var analysisTask = game.SubmitAsync(new AnalyzeCommand("target"), Terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        Assert.Equal("analyze", Assert.Single(game.Current.Operations).Type);
        Assert.Equal(analyzeDuration, game.Current.Operations[0].Duration);

        timeProvider.Advance(analyzeDuration);
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);

        var result = await analysisTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("target", result.Value!.Hostname);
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
            AllowAllActorPolicy.Instance);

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
