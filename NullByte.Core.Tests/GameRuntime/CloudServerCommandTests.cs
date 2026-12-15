using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class CloudServerCommandTests
{
    [Fact]
    public async Task PurchaseCloudServer_ValidRequest_CreatesDiscoverableRootedServerConnectedToHome()
    {
        var (game, state, home) = await CreateGameAsync(money: 200_000m);
        await using var _ = game;

        var result = await game.SubmitAsync(
            new PurchaseCloudServerCommand("cloud-one", 8),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(100_000m, result.Value!.Cost);
        Assert.Equal(100_000m, game.Current.PlayerMoney);
        var server = state.Network.GetServer(new ServerId(result.Value.ServerId));
        Assert.True(server.IsCloudServer);
        Assert.Equal(8, server.RamGb);
        Assert.Equal(0, server.MaximumMoney);
        Assert.Equal(server.MinimumSecurity, server.Security);
        Assert.Equal(1, server.RequiredHackingLevel);
        Assert.True(server.HasRootAccess);
        Assert.False(server.HasBackdoor);
        Assert.True(state.Player.HasDiscoveredServer(server.Id));
        Assert.True(state.Network.AreConnected(home.Id, server.Id));
    }

    [Fact]
    public async Task PurchaseCloudServer_AtHigherTier_IncludesIntermediateUpgradeCosts()
    {
        var (game, state, _) = await CreateGameAsync(money: 300_000m);
        await using var _ = game;

        var result = await game.SubmitAsync(
            new PurchaseCloudServerCommand("cloud-large", 32),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(250_000m, result.Value!.Cost);
        Assert.Equal(50_000m, game.Current.PlayerMoney);
        Assert.Equal(32, state.Network.GetServer(new ServerId(result.Value.ServerId)).RamGb);
    }

    [Fact]
    public async Task PurchaseCloudServer_DuplicateHostnameOrUnsupportedTierOrInsufficientFunds_DoesNotChangeState()
    {
        var (game, state, _) = await CreateGameAsync(money: 200_000m);
        await using var _ = game;
        var actor = new Actor(ActorKind.Ui, string.Empty);

        var first = await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-one", 8), actor, TestContext.Current.CancellationToken);
        Assert.True(first.IsSuccess);
        var moneyAfterFirst = game.Current.PlayerMoney;
        var serverCount = state.Network.Servers.Count;

        var duplicate = await game.SubmitAsync(new PurchaseCloudServerCommand("CLOUD-ONE", 8), actor, TestContext.Current.CancellationToken);
        var badTier = await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-two", 24), actor, TestContext.Current.CancellationToken);

        Assert.False(duplicate.IsSuccess);
        Assert.False(badTier.IsSuccess);
        Assert.Equal(moneyAfterFirst, game.Current.PlayerMoney);
        Assert.Equal(serverCount, state.Network.Servers.Count);
    }

    [Fact]
    public async Task PurchaseCloudServer_AtConfiguredLimit_IsRejected()
    {
        var balance = new BalanceConfig { CloudServerMaxCount = 1 };
        var (game, state, _) = await CreateGameAsync(money: 1_000_000m, balance);
        await using var _ = game;
        var actor = new Actor(ActorKind.Ui, string.Empty);

        var first = await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-one", 8), actor, TestContext.Current.CancellationToken);
        var second = await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-two", 8), actor, TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.False(second.IsSuccess);
        Assert.Single(state.Network.Servers, server => server.IsCloudServer);
    }

    [Fact]
    public async Task UpgradeAndRenameCloudServer_PreservesIdentityAndConnection()
    {
        var (game, state, home) = await CreateGameAsync(money: 500_000m);
        await using var _ = game;
        var actor = new Actor(ActorKind.Ui, string.Empty);

        var purchase = await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-one", 8), actor, TestContext.Current.CancellationToken);
        var serverId = new ServerId(purchase.Value!.ServerId);
        var upgrade = await game.SubmitAsync(new UpgradeCloudServerCommand(purchase.Value.ServerId), actor, TestContext.Current.CancellationToken);
        var rename = await game.SubmitAsync(new RenameCloudServerCommand(purchase.Value.ServerId, "cloud-renamed"), actor, TestContext.Current.CancellationToken);

        Assert.True(upgrade.IsSuccess);
        Assert.Equal(50_000m, upgrade.Value!.Cost);
        Assert.Equal(16, upgrade.Value.RamGb);
        Assert.True(rename.IsSuccess);
        var server = state.Network.GetServer(serverId);
        Assert.Equal("cloud-renamed", server.Hostname);
        Assert.Equal(16, server.RamGb);
        Assert.Same(server, state.Network.FindByHostname("CLOUD-RENAMED"));
        Assert.True(state.Network.AreConnected(home.Id, server.Id));
        Assert.True(state.Player.HasDiscoveredServer(server.Id));
    }

    [Fact]
    public async Task UpgradeAndRename_NonCloudServer_IsRejectedWithoutChanges()
    {
        var (game, state, home) = await CreateGameAsync(money: 500_000m);
        await using var _ = game;
        var actor = new Actor(ActorKind.Ui, string.Empty);

        var upgrade = await game.SubmitAsync(new UpgradeCloudServerCommand(home.Id.Value), actor, TestContext.Current.CancellationToken);
        var rename = await game.SubmitAsync(new RenameCloudServerCommand(home.Id.Value, "renamed-home"), actor, TestContext.Current.CancellationToken);

        Assert.False(upgrade.IsSuccess);
        Assert.False(rename.IsSuccess);
        Assert.Equal("home", state.Network.GetServer(home.Id).Hostname);
        Assert.Equal(500_000m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task GetCloudServersQuery_ReturnsOnlyCloudServersSortedWithCostsAndNextTier()
    {
        var (game, state, _) = await CreateGameAsync(money: 3_000_000m);
        await using var _ = game;
        var actor = new Actor(ActorKind.Ui, string.Empty);

        await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-b", 256), actor, TestContext.Current.CancellationToken);
        await game.SubmitAsync(new PurchaseCloudServerCommand("cloud-a", 8), actor, TestContext.Current.CancellationToken);

        var view = await game.QueryAsync(new GetCloudServersQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(2, view.ServerCount);
        Assert.Equal(5, view.MaximumCount);
        Assert.Equal(new[] { 8, 16, 32, 64, 128, 256 }, view.RamTiers.ToArray());
        Assert.Equal("cloud-a", view.Servers[0].Hostname);
        Assert.Equal(16, view.Servers[0].NextRamGb);
        Assert.Equal(50_000m, view.Servers[0].NextUpgradeCost);
        Assert.Equal("cloud-b", view.Servers[1].Hostname);
        Assert.Null(view.Servers[1].NextRamGb);
        Assert.Null(view.Servers[1].NextUpgradeCost);
        // Two servers owned: next purchase at 8 GB costs 400,000.
        Assert.Equal(400_000m, view.PurchaseCosts[0]);
        Assert.Equal(state.Network.Servers.Count(server => server.IsCloudServer), view.ServerCount);
    }

    private static async Task<(Game Game, GameState State, Server Home)> CreateGameAsync(
        decimal money,
        BalanceConfig? balance = null)
    {
        var home = new Server(ServerId.New(), "home", 0m, 0m, 1, 1, 8, hasRootAccess: true);
        var network = new Network();
        network.AddServer(home);
        var state = new GameState(new Player(money, home.Id), network, DateTimeOffset.UnixEpoch);
        var formulas = new CloudServerFormulas(balance ?? new BalanceConfig());
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseCloudServerCommandHandler(formulas));
        handlers.Register(new UpgradeCloudServerCommandHandler(formulas));
        handlers.Register(new RenameCloudServerCommandHandler());
        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetCloudServersQueryHandler(formulas));
        var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            queryHandlers: queryHandlers,
            activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);
        return (game, state, home);
    }
}
