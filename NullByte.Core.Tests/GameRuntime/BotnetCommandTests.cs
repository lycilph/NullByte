using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class BotnetCommandTests
{
    [Fact]
    public async Task PurchaseAndUpgradeNode_ValidFunds_ChangesBotnetAndMoney()
    {
        var state = new GameState(new Player(10_000m), new Network(), DateTimeOffset.UnixEpoch);
        var formulas = new BotnetFormulas(new BalanceConfig());
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseBotnetNodeCommandHandler(formulas));
        handlers.Register(new UpgradeBotnetNodeCommandHandler(formulas));
        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetBotnetStateQueryHandler(formulas));
        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            queryHandlers: queryHandlers, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);
        var actor = new Actor(ActorKind.Ui, string.Empty);

        var purchase = await game.SubmitAsync(new PurchaseBotnetNodeCommand(), actor, TestContext.Current.CancellationToken);
        var upgrade = await game.SubmitAsync(new UpgradeBotnetNodeCommand(0, BotnetUpgradeType.Level), actor, TestContext.Current.CancellationToken);
        var botnet = await game.QueryAsync(new GetBotnetStateQuery(), TestContext.Current.CancellationToken);

        Assert.True(purchase.IsSuccess);
        Assert.Equal(0, purchase.Value!.NodeIndex);
        Assert.True(upgrade.IsSuccess);
        Assert.Equal(2, botnet.Nodes[0].Level);
        Assert.Equal(8_500m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task PurchaseNode_InsufficientFunds_LeavesBotnetUnchanged()
    {
        var state = new GameState(new Player(999.99m), new Network(), DateTimeOffset.UnixEpoch);
        var formulas = new BotnetFormulas(new BalanceConfig());
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseBotnetNodeCommandHandler(formulas));
        var queryHandlers = new GameQueryHandlerRegistry();
        queryHandlers.Register(new GetBotnetStateQueryHandler(formulas));
        await using var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            queryHandlers: queryHandlers, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var result = await game.SubmitAsync(
            new PurchaseBotnetNodeCommand(),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);
        var botnet = await game.QueryAsync(new GetBotnetStateQuery(), TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(0, botnet.NodeCount);
        Assert.Equal(999.99m, game.Current.PlayerMoney);
    }
}
