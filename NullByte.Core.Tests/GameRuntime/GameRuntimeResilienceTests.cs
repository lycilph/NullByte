using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Activities;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameRuntimeResilienceTests
{
    private static readonly Actor terminal = new(ActorKind.Terminal, "");
    private static readonly TimeSpan waitLimit = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan step = TimeSpan.FromMilliseconds(10);

    [Fact]
    public async Task SubmitAsync_WhenOperationCompletionThrows_FailsTheCommandAndReportsTheException()
    {
        var (game, timeProvider, reported) = CreateGame(new StartOperationHandler(failCompletion: true));
        await using var gameScope = game;

        var submission = game.SubmitAsync(new StartOperationCommand(), terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        timeProvider.Advance(step * 2);

        var result = await submission.WaitAsync(waitLimit, TestContext.Current.CancellationToken);
        var exception = await reported.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Failed, result.Status);
        Assert.Equal(CommandResultCodes.OperationFailed, result.Code);
        Assert.Equal("Completion failure.", exception.Message);
    }

    [Fact]
    public async Task SubmitAsync_WhenOperationFollowUpThrows_KeepsTheAppliedResultAndReportsTheException()
    {
        var (game, timeProvider, reported) = CreateGame(new StartOperationHandler(failFollowUp: true));
        await using var gameScope = game;

        var submission = game.SubmitAsync(new StartOperationCommand(), terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        timeProvider.Advance(step * 2);

        var result = await submission.WaitAsync(waitLimit, TestContext.Current.CancellationToken);
        var exception = await reported.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

        // The completion already changed the game state, so the caller must see its result.
        Assert.True(result.IsSuccess);
        Assert.Equal(7, result.Value);
        Assert.Equal("Follow-up failure.", exception.Message);
    }

    [Fact]
    public async Task SubmitAsync_WhenCancelingCommandFails_LeavesTheOperationRunning()
    {
        var (game, _, _) = CreateGame(new StartOperationHandler(duration: TimeSpan.FromHours(1)));
        await using var gameScope = game;

        _ = game.SubmitAsync(new StartOperationCommand(), terminal, TestContext.Current.CancellationToken);
        await WaitForActiveOperationAsync(game);
        var operationId = game.Current.Operations[0].Id;

        var failed = await game.SubmitAsync(
            new CancelCommand(operationId, Fail: true), terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Failed, failed.Status);
        Assert.Single(game.Current.Operations);

        var succeeded = await game.SubmitAsync(
            new CancelCommand(operationId, Fail: false), terminal, TestContext.Current.CancellationToken);

        Assert.True(succeeded.IsSuccess);
        Assert.True(succeeded.Value);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task Views_WhenRuntimeFaults_EndWithAnErrorInsteadOfCompletion()
    {
        var timeProvider = new ManualTimeProvider();
        var registry = new CommandHandlerRegistry();
        registry.Register<StartOperationCommand, int>(new StartOperationHandler(factId: ""));
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: step, timeProvider: timeProvider), activityCatalog: ActivityCatalog.Empty);
        var observer = new TerminationObserver();
        using var subscription = game.Views.Subscribe(observer);

        try
        {
            _ = game.SubmitAsync(new StartOperationCommand(), terminal, TestContext.Current.CancellationToken);
            await WaitForActiveOperationAsync(game);
            timeProvider.Advance(step * 2);

            var error = await observer.Terminated.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

            Assert.NotNull(error);
        }
        finally
        {
            try
            {
                await game.DisposeAsync();
            }
            catch (InvalidOperationException)
            {
                // The runtime failure is the expected outcome of this test.
            }
        }
    }

    [Fact]
    public async Task Events_FirstSubscriberReceivesEventsPublishedBeforeItSubscribed()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<PublishCommand, int>(new PublishHandler());
        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        await game.SubmitAsync(new PublishCommand(), terminal, TestContext.Current.CancellationToken);
        var observer = new EventObserver(expected: 1);
        using var subscription = game.Events.Subscribe(observer);
        await game.SubmitAsync(new PublishCommand(), terminal, TestContext.Current.CancellationToken);

        var received = await observer.Completed.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken);

        Assert.Equal([1L], received);
    }

    [Fact]
    public async Task Events_SecondSubscriberDoesNotReceiveEarlierEvents()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<PublishCommand, int>(new PublishHandler());
        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
        var first = new EventObserver(expected: 2);
        using var firstSubscription = game.Events.Subscribe(first);

        await game.SubmitAsync(new PublishCommand(), terminal, TestContext.Current.CancellationToken);
        var second = new EventObserver(expected: 1);
        using var secondSubscription = game.Events.Subscribe(second);
        await game.SubmitAsync(new PublishCommand(), terminal, TestContext.Current.CancellationToken);

        Assert.Equal([1L, 2L], await first.Completed.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken));
        Assert.Equal([2L], await second.Completed.Task.WaitAsync(waitLimit, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void SeededRandomSource_FromTheSameState_ProducesTheSameSequence()
    {
        var first = new SeededRandomSource(42);
        var second = new SeededRandomSource(42);

        for (var i = 0; i < 100; i++)
        {
            var value = first.NextDouble();
            Assert.InRange(value, 0, Math.BitDecrement(1.0));
            Assert.Equal(value, second.NextDouble());
        }
    }

    [Fact]
    public void SeededRandomSource_RestoredFromItsState_ContinuesTheSequence()
    {
        var source = new SeededRandomSource(7);
        for (var i = 0; i < 10; i++)
            source.NextDouble();

        var restored = new SeededRandomSource(source.State);

        for (var i = 0; i < 10; i++)
            Assert.Equal(source.NextDouble(), restored.NextDouble());
    }

    private static (Game Game, ManualTimeProvider TimeProvider, TaskCompletionSource<Exception> Reported) CreateGame(
        StartOperationHandler handler)
    {
        var timeProvider = new ManualTimeProvider();
        var reported = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        var registry = new CommandHandlerRegistry();
        registry.Register<StartOperationCommand, int>(handler);
        registry.Register<CancelCommand, bool>(new CancelHandler());

        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: step,
                timeProvider: timeProvider,
                commandExceptionObserver: exception => reported.TrySetResult(exception)), activityCatalog: ActivityCatalog.Empty);

        return (game, timeProvider, reported);
    }

    private static async Task WaitForActiveOperationAsync(Game game)
    {
        using var timeout = new CancellationTokenSource(waitLimit);
        while (game.Current.Operations.IsEmpty)
            await Task.Delay(1, timeout.Token);
    }

    private sealed record StartOperationCommand : ICommand<int>;

    private sealed class StartOperationHandler(
        bool failCompletion = false,
        bool failFollowUp = false,
        string? factId = null,
        TimeSpan? duration = null) : ICommandHandler<StartOperationCommand, int>
    {
        public CommandResult<int> Handle(StartOperationCommand command, GameState state, CommandContext context)
        {
            var completion = context.StartOperation(
                "test-operation",
                "test-target",
                duration ?? step,
                _ => failCompletion ? throw new InvalidOperationException("Completion failure.") : 7,
                (_, operation) =>
                {
                    if (failFollowUp)
                        throw new InvalidOperationException("Follow-up failure.");

                    if (factId is not null)
                        operation.PublishFact(new TestFact(factId));
                });

            return CommandResult<int>.Pending(completion);
        }
    }

    private sealed record TestFact(string Id) : NullByte.Domain.Facts.IGameFact;

    private sealed record CancelCommand(string OperationId, bool Fail) : ICommand<bool>;

    private sealed class CancelHandler : ICommandHandler<CancelCommand, bool>
    {
        public CommandResult<bool> Handle(CancelCommand command, GameState state, CommandContext context)
        {
            var canceled = context.CancelOperation(command.OperationId);

            return command.Fail
                ? CommandResult<bool>.Failed("test-failure", "The command failed after requesting cancellation.")
                : CommandResult<bool>.Success(canceled);
        }
    }

    private sealed record PublishCommand : ICommand<int>;

    private sealed record TestEvent(long Sequence) : GameEvent(Sequence);

    private sealed class PublishHandler : ICommandHandler<PublishCommand, int>
    {
        public CommandResult<int> Handle(PublishCommand command, GameState state, CommandContext context)
        {
            context.PublishEvent(sequence => new TestEvent(sequence));
            return CommandResult<int>.Success(0);
        }
    }

    private sealed class EventObserver(int expected) : IObserver<GameEvent>
    {
        private readonly List<long> received = [];

        public TaskCompletionSource<IReadOnlyList<long>> Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
            lock (received)
            {
                received.Add(value.Sequence);
                if (received.Count == expected)
                    Completed.TrySetResult(received.ToArray());
            }
        }

        public void OnError(Exception error) => Completed.TrySetException(error);

        public void OnCompleted()
        {
        }
    }

    private sealed class TerminationObserver : IObserver<GameDynamicView>
    {
        public TaskCompletionSource<Exception?> Terminated { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameDynamicView value)
        {
        }

        public void OnError(Exception error) => Terminated.TrySetResult(error);

        public void OnCompleted() => Terminated.TrySetResult(null);
    }
}
