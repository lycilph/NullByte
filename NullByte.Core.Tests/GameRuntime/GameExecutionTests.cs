using System.Collections.Concurrent;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameExecutionTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task SubmitAsync_ConcurrentCommands_AppliesEveryCommandAndPublishesFinalSnapshot()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 32, maximumCommandsPerBatch: 8));

        var submissions = Enumerable.Range(0, 100)
            .Select(_ => game.SubmitAsync(new AddMoneyCommand(1), Terminal, TestContext.Current.CancellationToken))
            .ToArray();

        var results = await Task.WhenAll(submissions);

        Assert.All(results, result => Assert.True(result.IsSuccess));
        Assert.Equal(100m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task SubmitAsync_SequentiallyAcceptedCommands_ExecutesInFifoOrder()
    {
        var executionOrder = new ConcurrentQueue<int>();
        var registry = new CommandHandlerRegistry();
        registry.Register<SequenceCommand, int>(new SequenceHandler(executionOrder));

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 64, maximumCommandsPerBatch: 4));

        var submissions = Enumerable.Range(1, 40)
            .Select(value => game.SubmitAsync(new SequenceCommand(value), Terminal, TestContext.Current.CancellationToken))
            .ToArray();

        await Task.WhenAll(submissions);

        Assert.Equal(Enumerable.Range(1, 40), executionOrder);
    }

    [Fact]
    public async Task SubmitAsync_CommandsExecuteOnOneDedicatedOwnerThread()
    {
        var threadIds = new ConcurrentBag<int>();
        var registry = new CommandHandlerRegistry();
        registry.Register<ThreadCommand, int>(new ThreadHandler(threadIds));

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 64, maximumCommandsPerBatch: 8));

        var submissions = Enumerable.Range(0, 40)
            .Select(_ => game.SubmitAsync(new ThreadCommand(), Terminal, TestContext.Current.CancellationToken))
            .ToArray();

        await Task.WhenAll(submissions);

        Assert.Single(threadIds.Distinct());
        Assert.DoesNotContain(Environment.CurrentManagedThreadId, threadIds);
    }

    [Fact]
    public async Task SubmitAsync_CancellationBeforeAcceptance_DoesNotExecuteCommand()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => game.SubmitAsync(new AddMoneyCommand(10), Terminal, cancellation.Token));

        Assert.Equal(0m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task SubmitAsync_CancellationAfterAcceptance_DoesNotAbandonCommand()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var registry = new CommandHandlerRegistry();
        registry.Register<BlockCommand, decimal>(
            new BlockHandler(handlerStarted, releaseHandler, TestContext.Current.CancellationToken));
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 4, maximumCommandsPerBatch: 4));

        var blockingSubmission = game.SubmitAsync(
            new BlockCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(handlerStarted.Wait(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var acceptedSubmission = game.SubmitAsync(
            new AddMoneyCommand(25),
            Terminal,
            cancellation.Token);

        cancellation.Cancel();
        releaseHandler.Set();

        await blockingSubmission;
        var result = await acceptedSubmission;

        Assert.True(result.IsSuccess);
        Assert.Equal(25m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task SubmitAsync_WhenMailboxIsFull_CancellationPreventsAcceptance()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var registry = new CommandHandlerRegistry();
        registry.Register<BlockCommand, decimal>(new BlockHandler(handlerStarted, releaseHandler, TestContext.Current.CancellationToken));
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 1, maximumCommandsPerBatch: 1));

        var runningSubmission = game.SubmitAsync(
            new BlockCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(handlerStarted.Wait(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        var queuedSubmission = game.SubmitAsync(
            new AddMoneyCommand(5), Terminal, TestContext.Current.CancellationToken);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var waitingSubmission = game.SubmitAsync(new AddMoneyCommand(10), Terminal, cancellation.Token);

        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waitingSubmission);

        releaseHandler.Set();
        await runningSubmission;
        await queuedSubmission;

        Assert.Equal(5m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task DisposeAsync_StopsAcceptanceAndDrainsAcceptedCommands()
    {
        using var handlerStarted = new ManualResetEventSlim();
        using var releaseHandler = new ManualResetEventSlim();
        var registry = new CommandHandlerRegistry();
        registry.Register<BlockCommand, decimal>(new BlockHandler(handlerStarted, releaseHandler, TestContext.Current.CancellationToken));
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            new GameRuntimeOptions(mailboxCapacity: 2, maximumCommandsPerBatch: 1));

        var runningSubmission = game.SubmitAsync(
            new BlockCommand(), Terminal, TestContext.Current.CancellationToken);
        Assert.True(handlerStarted.Wait(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        var queuedSubmission = game.SubmitAsync(
            new AddMoneyCommand(7), Terminal, TestContext.Current.CancellationToken);

        var disposal = game.DisposeAsync().AsTask();
        releaseHandler.Set();

        await runningSubmission;
        await queuedSubmission;
        await disposal;

        Assert.Equal(7m, game.Current.PlayerMoney);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => game.SubmitAsync(
                new AddMoneyCommand(1), Terminal, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task SubmitAsync_CompletesAfterPublishingUpdatedSnapshot()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<AddMoneyCommand, decimal>(new AddMoneyHandler());

        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry);

        var result = await game.SubmitAsync(
            new AddMoneyCommand(12), Terminal, TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(12m, game.Current.PlayerMoney);
        Assert.Equal(12m, result.Value);
    }

    private sealed record AddMoneyCommand(decimal Amount) : ICommand<decimal>;

    private sealed class AddMoneyHandler : ICommandHandler<AddMoneyCommand, decimal>
    {
        public CommandResult<decimal> Handle(
            AddMoneyCommand command,
            GameState state,
            CommandContext context)
        {
            state.Player.AddMoney(command.Amount);
            return CommandResult<decimal>.Success(state.Player.Money);
        }
    }

    private sealed record SequenceCommand(int Value) : ICommand<int>;

    private sealed class SequenceHandler(ConcurrentQueue<int> executionOrder)
        : ICommandHandler<SequenceCommand, int>
    {
        public CommandResult<int> Handle(
            SequenceCommand command,
            GameState state,
            CommandContext context)
        {
            executionOrder.Enqueue(command.Value);
            return CommandResult<int>.Success(command.Value);
        }
    }

    private sealed record ThreadCommand : ICommand<int>;

    private sealed class ThreadHandler(ConcurrentBag<int> threadIds)
        : ICommandHandler<ThreadCommand, int>
    {
        public CommandResult<int> Handle(
            ThreadCommand command,
            GameState state,
            CommandContext context)
        {
            threadIds.Add(Environment.CurrentManagedThreadId);
            return CommandResult<int>.Success(1);
        }
    }

    private sealed record BlockCommand : ICommand<decimal>;

    private sealed class BlockHandler(
        ManualResetEventSlim handlerStarted,
        ManualResetEventSlim releaseHandler,
        CancellationToken cancellationToken) : ICommandHandler<BlockCommand, decimal>
    {
        public CommandResult<decimal> Handle(
            BlockCommand command,
            GameState state,
            CommandContext context)
        {
            handlerStarted.Set();
            if (!releaseHandler.Wait(TimeSpan.FromSeconds(5), cancellationToken))
                throw new TimeoutException("The test did not release the command handler.");

            return CommandResult<decimal>.Success(state.Player.Money);
        }
    }
}
