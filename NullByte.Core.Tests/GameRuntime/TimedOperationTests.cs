using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class TimedOperationTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, "");

    [Fact]
    public async Task SubmitAsync_TimedOperation_CompletesOnGameTimeAndPublishesResultingSnapshot()
    {
        var timeProvider = new ManualTimeProvider();
        var registry = new CommandHandlerRegistry();
        registry.Register<StartOperationCommand, int>(new StartOperationHandler());
        registry.Register<PingCommand, int>(new PingHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(50),
                timeProvider: timeProvider), activityCatalog: ActivityCatalog.Empty);

        var operationTask = game.SubmitAsync(
            new StartOperationCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        await WaitForActiveOperationAsync(game);

        Assert.False(operationTask.IsCompleted);
        Assert.Single(game.Current.Operations);
        Assert.Equal("test-target", game.Current.Operations[0].Target);
        Assert.Equal(TimeSpan.Zero, game.Current.Operations[0].Elapsed);
        Assert.Equal(0m, game.Current.PlayerMoney);

        timeProvider.Advance(TimeSpan.FromMilliseconds(100));

        var ping = await game.SubmitAsync(
            new PingCommand(),
            Terminal,
            TestContext.Current.CancellationToken);

        var operation = await operationTask.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.True(ping.IsSuccess);
        Assert.True(operation.IsSuccess);
        Assert.Equal(42, operation.Value);
        Assert.Equal(5m, game.Current.PlayerMoney);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task SubmitAsync_OperationsCompletingInTheSameStep_PublishEventsInStartOrder()
    {
        var timeProvider = new ManualTimeProvider();
        var registry = new CommandHandlerRegistry();
        registry.Register<StartTwoOperationsCommand, int>(new StartTwoOperationsHandler());
        registry.Register<PingCommand, int>(new PingHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(50),
                timeProvider: timeProvider), activityCatalog: ActivityCatalog.Empty);

        var recorder = new EventRecorder(expectedCount: 2);
        using var subscription = game.Events.Subscribe(recorder);

        var operationTask = game.SubmitAsync(
            new StartTwoOperationsCommand(),
            Terminal,
            TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);

        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        await game.SubmitAsync(new PingCommand(), Terminal, TestContext.Current.CancellationToken);
        await operationTask.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var events = await recorder.Completed.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Equal(["first", "second"], events.Select(e => ((NamedEvent)e).Name));
        Assert.Equal([1L, 2L], events.Select(e => e.Sequence));
    }

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed record StartOperationCommand : ICommand<int>;

    private sealed class StartOperationHandler : ICommandHandler<StartOperationCommand, int>
    {
        public CommandResult<int> Handle(
            StartOperationCommand command,
            GameState state,
            CommandContext context)
        {
            var completion = context.StartOperation(
                "test-operation",
                "test-target",
                TimeSpan.FromMilliseconds(100),
                gameState =>
                {
                    gameState.Player.AddMoney(5);
                    return 42;
                });

            return CommandResult<int>.Pending(completion);
        }
    }

    private sealed record StartTwoOperationsCommand : ICommand<int>;

    private sealed record NamedEvent(long Sequence, string Name) : GameEvent(Sequence);

    private sealed class StartTwoOperationsHandler : ICommandHandler<StartTwoOperationsCommand, int>
    {
        public CommandResult<int> Handle(
            StartTwoOperationsCommand command,
            GameState state,
            CommandContext context)
        {
            var first = StartNamedOperation(context, "first");
            StartNamedOperation(context, "second");

            return CommandResult<int>.Pending(first);
        }

        private static Task<int> StartNamedOperation(CommandContext context, string name) =>
            context.StartOperation(
                "test-operation",
                name,
                TimeSpan.FromMilliseconds(100),
                _ => 1,
                (_, operation) => operation.PublishEvent(sequence => new NamedEvent(sequence, name)));
    }

    private sealed class EventRecorder(int expectedCount) : IObserver<GameEvent>
    {
        private readonly List<GameEvent> events = [];
        private readonly TaskCompletionSource<IReadOnlyList<GameEvent>> completed =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<IReadOnlyList<GameEvent>> Completed => completed.Task;

        public void OnNext(GameEvent value)
        {
            lock (events)
            {
                events.Add(value);
                if (events.Count == expectedCount)
                    completed.TrySetResult(events.ToArray());
            }
        }

        public void OnError(Exception error) => completed.TrySetException(error);

        public void OnCompleted()
        {
        }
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
