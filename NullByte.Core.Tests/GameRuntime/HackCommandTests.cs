using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class HackCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task HackCommand_SuccessfulAttempt_TransfersMoneyOnlyAfterConfiguredGameTime()
    {
        var timeProvider = new ManualTimeProvider();
        var network = new Network();
        var home = new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            money: 0,
            maximumMoney: 0,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(home);
        var target = new Server(
            new ServerId(Guid.NewGuid()),
            "target",
            money: 500,
            maximumMoney: 1_000,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(target);
        network.Connect(home.Id, target.Id);
        var player = new Player(0, home.Id);
        player.DiscoverServer(target.Id);
        player.ConnectToServer(target.Id);

        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        var balance = TestBalance();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var mechanics = new ServerActionMechanics(formulas, () => 0);
        var registry = new CommandHandlerRegistry();
        registry.Register<HackCommand, HackResult>(
            new HackCommandHandler(formulas, mechanics));
        registry.Register<PingCommand, int>(new PingHandler());

        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(50),
                timeProvider: timeProvider),
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        await WaitForActiveOperationAsync(game);

        Assert.False(hackTask.IsCompleted);
        Assert.Equal(0m, game.Current.PlayerMoney);
        Assert.Single(game.Current.Operations);
        Assert.Equal("hack", game.Current.Operations[0].Type);
        Assert.Equal("target", game.Current.Operations[0].Target);

        timeProvider.Advance(TimeSpan.FromSeconds(1));

        var ping = await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        var result = await hackTask.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(ping.IsSuccess);
        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.True(result.Value.Succeeded);
        Assert.True(result.Value.MoneyTransferred > 0);
        Assert.Equal(result.Value.MoneyTransferred, game.Current.PlayerMoney);
        Assert.Empty(game.Current.Operations);
        var targetDetails = await game.QueryAsync(
            new GetServerDetailsQuery(target.Id.Value),
            TestContext.Current.CancellationToken);
        Assert.NotNull(targetDetails);
        Assert.Equal(500m - result.Value.MoneyTransferred, targetDetails.Money);
        Assert.True(targetDetails.Security > 1);
    }

    [Fact]
    public async Task HackCommand_WithoutCurrentServer_IsRejected()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<HackCommand, HackResult>(
            CreateHandler(new FixedRandomSource(0.1)));

        var state = GameRuntimeTestFactory.CreateState();
        await using var game = new Game(
            state,
            registry,
            AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("not-connected", result.Code);
        Assert.False(state.Progression.HasResolvedHackAttempt);
        Assert.Empty(game.Current.Operations);
    }


    [Fact]
    public async Task CancelOperationCommand_CancelsOwnedHackWithoutApplyingGameplayEffects()
    {
        var timeProvider = new ManualTimeProvider();
        var network = new Network();
        var target = new Server(
            new ServerId(Guid.NewGuid()),
            "target",
            money: 500,
            maximumMoney: 1_000,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(target);

        var registry = new CommandHandlerRegistry();
        registry.Register<HackCommand, HackResult>(
            CreateHandler(new FixedRandomSource(0)));
        registry.Register<CancelOperationCommand, bool>(new CancelOperationCommandHandler());

        await using var game = new Game(
            new GameState(new Player(0, target.Id), network, DateTimeOffset.UtcNow),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            queryHandlers: CreateQueryHandlers(), activityCatalog: ActivityCatalog.Empty);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        var operationId = game.Current.Operations.Single().Id;
        var cancelResult = await game.SubmitAsync(
            new CancelOperationCommand(operationId),
            Terminal,
            TestContext.Current.CancellationToken);
        var hackResult = await hackTask.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(cancelResult.IsSuccess);
        Assert.True(cancelResult.Value);
        Assert.Equal(CommandResultStatus.Rejected, hackResult.Status);
        Assert.Equal("operation-canceled", hackResult.Code);
        Assert.Equal(0m, game.Current.PlayerMoney);
        var targetDetails = await game.QueryAsync(
            new GetServerDetailsQuery(target.Id.Value),
            TestContext.Current.CancellationToken);
        Assert.NotNull(targetDetails);
        Assert.Equal(500m, targetDetails.Money);
        Assert.Equal(1d, targetDetails.Security);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task CancelOperationCommand_DifferentActorCannotCancelAnotherActorsOperation()
    {
        var network = new Network();
        var target = new Server(
            new ServerId(Guid.NewGuid()),
            "target",
            money: 500,
            maximumMoney: 1_000,
            minimumSecurity: 1,
            security: 1,
            ramGb: 8,
            hasRootAccess: true);
        network.AddServer(target);

        var registry = new CommandHandlerRegistry();
        registry.Register<HackCommand, HackResult>(
            CreateHandler(new FixedRandomSource(0)));
        registry.Register<CancelOperationCommand, bool>(new CancelOperationCommandHandler());
        registry.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        await using var game = new Game(
            new GameState(new Player(0, target.Id), network, DateTimeOffset.UtcNow),
            registry,
            AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var hackTask = game.SubmitAsync(
            new HackCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        var operationId = game.Current.Operations.Single().Id;
        var unauthorized = await game.SubmitAsync(
            new CancelOperationCommand(operationId),
            new Actor(ActorKind.Script, "other-script"),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, unauthorized.Status);
        Assert.Single(game.Current.Operations);

        var ownerCancellation = await game.SubmitAsync(
            new CancelOwnedOperationsCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        var hackResult = await hackTask.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(ownerCancellation.IsSuccess);
        Assert.Equal(1, ownerCancellation.Value);
        Assert.Equal("operation-canceled", hackResult.Code);
        Assert.Empty(game.Current.Operations);
        Assert.Equal(0m, game.Current.PlayerMoney);
    }

    private static GameQueryHandlerRegistry CreateQueryHandlers()
    {
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetServerDetailsQueryHandler());
        return queries;
    }

    private static HackCommandHandler CreateHandler(IRandomSource random)
    {
        var balance = TestBalance();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        return new HackCommandHandler(formulas, new ServerActionMechanics(formulas, random.NextDouble));
    }

    private static BalanceConfig TestBalance() => new()
    {
        HackTimeMultiplier = 1,
        HackDifficultyFactor = 1,
        HackDifficultyBase = 0,
        HackSkillBase = 0
    };

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed class FixedRandomSource(double value) : IRandomSource
    {
        public double NextDouble() => value;
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(
            PingCommand command,
            GameState state,
            CommandContext context) => CommandResult<int>.Success(1);
    }
}
