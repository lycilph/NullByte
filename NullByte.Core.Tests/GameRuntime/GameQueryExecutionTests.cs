using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameQueryExecutionTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public async Task QueryAsync_WhenClockIsPaused_ExecutesOnOwnerThreadAndCompletes()
    {
        var ownerThread = 0;
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new MoneyQueryHandler(() => ownerThread = Environment.CurrentManagedThreadId));

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(17m),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var result = await game.QueryAsync(new MoneyQuery(), TestContext.Current.CancellationToken);

        Assert.Equal(17m, result);
        Assert.NotEqual(Environment.CurrentManagedThreadId, ownerThread);
    }

    [Fact]
    public async Task QueryAsync_AfterAcceptedCommand_ObservesCommandStateAtPublicationBoundary()
    {
        var commands = new CommandHandlerRegistry();
        commands.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new MoneyQueryHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(5m),
            commands,
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var commandTask = game.SubmitAsync(
            new AddMoneyCommand(12m),
            Terminal,
            TestContext.Current.CancellationToken);
        var queryTask = game.QueryAsync(new MoneyQuery(), TestContext.Current.CancellationToken);

        var commandResult = await commandTask;
        var money = await queryTask;

        Assert.True(commandResult.IsSuccess);
        Assert.Equal(17m, money);
        Assert.Equal(money, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task QueryAsync_BeforeCommandInSameBatch_ReturnsStateAtItsFifoPosition()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var commands = new CommandHandlerRegistry();
        commands.Register<BlockCommand, decimal>(
            new BlockHandler(handlerStarted, releaseHandler, TestContext.Current.CancellationToken));
        commands.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new MoneyQueryHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(5m),
            commands,
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var blockingCommandTask = game.SubmitAsync(
            new BlockCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        Assert.True(handlerStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        // Keep the owner thread occupied until both requests are in the mailbox.
        var queryTask = game.QueryAsync(new MoneyQuery(), TestContext.Current.CancellationToken);
        var commandTask = game.SubmitAsync(
            new AddMoneyCommand(12m),
            Terminal,
            TestContext.Current.CancellationToken);
        releaseHandler.Set();

        await blockingCommandTask;
        var queryResult = await queryTask;
        var commandResult = await commandTask;

        Assert.Equal(5m, queryResult);
        Assert.True(commandResult.IsSuccess);
        Assert.Equal(17m, commandResult.Value);
        Assert.Equal(17m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task QueryAsync_WhenHandlerThrows_FaultsOnlyQueryAndKeepsRuntimeAvailable()
    {
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new ThrowingQueryHandler());
        queries.Register(new PingQueryHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(17m),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => game.QueryAsync(new FailingQuery(), TestContext.Current.CancellationToken));

        Assert.Equal("The query handler failed.", exception.Message);

        var result = await game.QueryAsync(new PingQuery(), TestContext.Current.CancellationToken);
        Assert.Equal(17m, result);
    }

    [Fact]
    public async Task QueryAsync_CanceledWhileQueued_SkipsHandler()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var commands = new CommandHandlerRegistry();
        commands.Register<BlockCommand, decimal>(
            new BlockHandler(handlerStarted, releaseHandler, TestContext.Current.CancellationToken));
        var queryInvoked = 0;
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new MoneyQueryHandler(() => Interlocked.Increment(ref queryInvoked)));
        queries.Register(new PingQueryHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            commands,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(mailboxCapacity: 4, maximumCommandsPerBatch: 1),
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        var blockingCommand = game.SubmitAsync(
            new BlockCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        Assert.True(handlerStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var queryTask = game.QueryAsync(new MoneyQuery(), cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queryTask);
        releaseHandler.Set();
        await blockingCommand;
        await game.QueryAsync(new PingQuery(), TestContext.Current.CancellationToken);

        // The later query can complete only after the canceled query ahead of it was skipped.
        Assert.Equal(0, queryInvoked);
    }

    [Fact]
    public async Task QueryAsync_CanceledAfterHandlerStarts_CancelsWaitButAllowsHandlerToFinish()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var queries = new GameQueryHandlerRegistry();
        queries.Register(new BlockingQueryHandler(handlerStarted, releaseHandler));
        queries.Register(new PingQueryHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(9m),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            queryHandlers: queries, activityCatalog: ActivityCatalog.Empty);
        game.Clock.SetSpeedMultiplier(0);

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var queryTask = game.QueryAsync(new BlockingQuery(), cancellation.Token);
        Assert.True(handlerStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queryTask);
        releaseHandler.Set();

        var result = await game.QueryAsync(new PingQuery(), TestContext.Current.CancellationToken);
        Assert.Equal(9m, result);
    }

    private sealed record FailingQuery : IGameQuery<decimal>;

    private sealed class ThrowingQueryHandler : IGameQueryHandler<FailingQuery, decimal>
    {
        public decimal Handle(FailingQuery query, GameState state) =>
            throw new InvalidOperationException("The query handler failed.");
    }

    private sealed record MoneyQuery : IGameQuery<decimal>;

    private sealed record PingQuery : IGameQuery<decimal>;

    private sealed class MoneyQueryHandler(Action? invoked = null) : IGameQueryHandler<MoneyQuery, decimal>
    {
        public decimal Handle(MoneyQuery query, GameState state)
        {
            invoked?.Invoke();
            return state.Player.Money;
        }
    }

    private sealed class BlockingQueryHandler(
        ManualResetEventSlim started,
        ManualResetEventSlim release) : IGameQueryHandler<BlockingQuery, decimal>
    {
        public decimal Handle(BlockingQuery query, GameState state)
        {
            started.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The test did not release the query handler.");
            return state.Player.Money;
        }
    }

    private sealed record BlockingQuery : IGameQuery<decimal>;

    private sealed class PingQueryHandler : IGameQueryHandler<PingQuery, decimal>
    {
        public decimal Handle(PingQuery query, GameState state) => state.Player.Money;
    }

    private sealed record AddMoneyCommand(decimal Amount) : ICommand<decimal>;

    private sealed class AddMoneyHandler : ICommandHandler<AddMoneyCommand, decimal>
    {
        public CommandResult<decimal> Handle(AddMoneyCommand command, GameState state, CommandContext context)
        {
            state.Player.AddMoney(command.Amount);
            return CommandResult<decimal>.Success(state.Player.Money);
        }
    }

    private sealed record BlockCommand : ICommand<decimal>;

    private sealed class BlockHandler(
        ManualResetEventSlim started,
        ManualResetEventSlim release,
        CancellationToken cancellationToken) : ICommandHandler<BlockCommand, decimal>
    {
        public CommandResult<decimal> Handle(BlockCommand command, GameState state, CommandContext context)
        {
            started.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5), cancellationToken))
                throw new TimeoutException("The test did not release the command handler.");
            return CommandResult<decimal>.Success(state.Player.Money);
        }
    }
}
