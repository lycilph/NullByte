using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class ServerActionCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public async Task GrowAndWeakenCommands_CompleteAfterTheirTimedOperations()
    {
        var timeProvider = new ManualTimeProvider();
        var target = CreateServer("target");
        var network = new Network();
        network.AddServer(target);
        var state = new GameState(new Player(0, target.Id), network, DateTimeOffset.UtcNow);
        var balance = FastBalance();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var mechanics = new ServerActionMechanics(formulas, () => 0);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<GrowCommand, GrowResult>(new GrowCommandHandler(formulas, mechanics));
        handlers.Register<WeakenCommand, WeakenResult>(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register<PingCommand, int>(new PingHandler());

        await using var game = new Game(
            state, handlers, AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            activityCatalog: ActivityCatalog.Empty);

        var initialMoney = target.Money;
        var grow = game.SubmitAsync(new GrowCommand(), Terminal, TestContext.Current.CancellationToken);
        await WaitForOperationAsync(game, "grow");
        Assert.False(grow.IsCompleted);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var growResult = await grow.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(growResult.IsSuccess);
        Assert.True(growResult.Value!.MoneyGrown > 0);
        Assert.True(game.Current.Operations.IsEmpty);

        var securityAfterGrow = target.Security;
        var weaken = game.SubmitAsync(new WeakenCommand(), Terminal, TestContext.Current.CancellationToken);
        // No operation polling here: accumulated backlog can complete the weaken
        // operation before a poll observes it. Advancing time and pinging (FIFO)
        // guarantees the command was processed; the await below proves completion.
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var weakenResult = await weaken.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.True(weakenResult.IsSuccess);
        Assert.True(weakenResult.Value!.SecurityReduced > 0);
        Assert.True(target.Security < securityAfterGrow);
        Assert.True(target.Money > initialMoney);
    }

    [Fact]
    public async Task BackdoorCommand_InstallsBackdoorAfterTimedOperation()
    {
        var timeProvider = new ManualTimeProvider();
        var target = CreateServer("target");
        var network = new Network();
        network.AddServer(target);
        var state = new GameState(new Player(0, target.Id), network, DateTimeOffset.UtcNow);
        var balance = FastBalance();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var handlers = new CommandHandlerRegistry();
        handlers.Register<BackdoorCommand, BackdoorResult>(
            new BackdoorCommandHandler(formulas, new ServerActionMechanics(formulas, () => 0)));
        handlers.Register<PingCommand, int>(new PingHandler());
        await using var game = new Game(
            state, handlers, AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(timeProvider: timeProvider),
            activityCatalog: ActivityCatalog.Empty);

        var install = game.SubmitAsync(new BackdoorCommand(), Terminal, TestContext.Current.CancellationToken);
        await WaitForOperationAsync(game, "backdoor");
        Assert.False(install.IsCompleted);
        Assert.False(target.HasBackdoor);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        var result = await install.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal("target", result.Value!.TargetHostname);
        Assert.True(target.HasBackdoor);
    }

    [Fact]
    public async Task BackdoorCommand_RejectsInsufficientHackingLevel()
    {
        var target = CreateServer("target", requiredLevel: 2);
        var network = new Network();
        network.AddServer(target);
        var balance = FastBalance();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var handlers = new CommandHandlerRegistry();
        handlers.Register<BackdoorCommand, BackdoorResult>(
            new BackdoorCommandHandler(formulas, new ServerActionMechanics(formulas, () => 0)));
        await using var game = new Game(
            new GameState(new Player(0, target.Id), network, DateTimeOffset.UtcNow),
            handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        var result = await game.SubmitAsync(new BackdoorCommand(), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("hacking-level-too-low", result.Code);
        Assert.Empty(game.Current.Operations);
        Assert.False(target.HasBackdoor);
    }

    private static BalanceConfig FastBalance() => new()
    {
        HackTimeMultiplier = 0.001,
        HackDifficultyFactor = 1,
        HackDifficultyBase = 1,
        HackSkillBase = 1,
        GrowDurationMultiplier = 1,
        WeakenDurationMultiplier = 1,
        BackdoorDurationMultiplier = 1
    };

    private static Server CreateServer(string hostname, int requiredLevel = 1) =>
        new(new ServerId(Guid.NewGuid()), hostname, 500, 1_000, 1, 1, 8,
            hasRootAccess: true, baseDifficulty: 10, requiredHackingLevel: requiredLevel, growthParameter: 50);

    private static async Task WaitForOperationAsync(Game game, string type)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!game.Current.Operations.Any(operation => operation.Type == type))
            await Task.Delay(1, timeout.Token);
    }

    private sealed record PingCommand : ICommand<int>;

    private sealed class PingHandler : ICommandHandler<PingCommand, int>
    {
        public CommandResult<int> Handle(PingCommand command, GameState state, CommandContext context)
            => CommandResult<int>.Success(1);
    }
}
