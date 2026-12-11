using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class AddPlayerMoneyCommandTests
{
    [Fact]
    public async Task AddPlayerMoney_PositiveAmount_IncreasesBalance()
    {
        var state = new GameState(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch);
        await using var game = CreateGame(state);

        var result = await game.SubmitAsync(
            new AddPlayerMoneyCommand(250_000m),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(250_000m, result.Value!.AmountAdded);
        Assert.Equal(251_000m, result.Value.PlayerMoney);
        Assert.Equal(251_000m, game.Current.PlayerMoney);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task AddPlayerMoney_NonPositiveAmount_IsRejectedWithoutChangingBalance(decimal amount)
    {
        var state = new GameState(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch);
        await using var game = CreateGame(state);

        var result = await game.SubmitAsync(
            new AddPlayerMoneyCommand(amount),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(1_000m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task AddPlayerMoney_AmountExceedingMaximumBalance_IsRejectedWithoutChangingBalance()
    {
        var state = new GameState(new Player(decimal.MaxValue - 10m), new Network(), DateTimeOffset.UnixEpoch);
        await using var game = CreateGame(state);

        var result = await game.SubmitAsync(
            new AddPlayerMoneyCommand(100m),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsSuccess);
        Assert.Equal(decimal.MaxValue - 10m, game.Current.PlayerMoney);
    }

    private static Game CreateGame(GameState state)
    {
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new AddPlayerMoneyCommandHandler());
        var game = new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);
        return game;
    }
}
