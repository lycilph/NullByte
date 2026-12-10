using NullByte.Domain.Activities;
using System.Collections.Concurrent;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameEventDeliveryTests
{
    [Fact]
    public async Task SubmitAsync_PublishesEventsOffOwnerThreadInSequenceOrder()
    {
        var handler = new PublishingHandler();
        var registry = new CommandHandlerRegistry();
        registry.Register<PublishCommand, int>(handler);

        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
        var observer = new RecordingObserver();
        using var subscription = game.Events.Subscribe(observer);

        var result = await game.SubmitAsync(
            new PublishCommand(),
            new Actor(ActorKind.Terminal, ""),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        var received = await observer.Received.Task.WaitAsync(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(1, received.Sequence);
        Assert.NotEqual(handler.ExecutionThreadId, received.DeliveryThreadId);
    }

    [Fact]
    public async Task SubmitAsync_RejectedAndFailedCommands_DiscardStagedEvents()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<OutcomeCommand, int>(new OutcomeHandler());

        await using var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            registry,
            AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
        var observer = new RecordingObserver();
        using var subscription = game.Events.Subscribe(observer);

        var rejected = await game.SubmitAsync(
            new OutcomeCommand(CommandResultStatus.Rejected),
            new Actor(ActorKind.Terminal, ""),
            TestContext.Current.CancellationToken);
        var failed = await game.SubmitAsync(
            new OutcomeCommand(CommandResultStatus.Failed),
            new Actor(ActorKind.Terminal, ""),
            TestContext.Current.CancellationToken);
        var succeeded = await game.SubmitAsync(
            new OutcomeCommand(CommandResultStatus.Succeeded),
            new Actor(ActorKind.Terminal, ""),
            TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, rejected.Status);
        Assert.Equal(CommandResultStatus.Failed, failed.Status);
        Assert.True(succeeded.IsSuccess);

        await game.DisposeAsync();
        await observer.Completed.Task.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        var receivedEvents = observer.Events.ToArray();
        var received = Assert.Single(receivedEvents);
        Assert.Equal("Succeeded", received.Name);
        Assert.Equal(1, received.Sequence);
    }

    [Fact]
    public async Task Subscribe_AfterGameDisposal_NotifiesObserverOfCompletion()
    {
        var registry = new CommandHandlerRegistry();
        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);

        await game.DisposeAsync();

        var observer = new CompletionObserver();
        using var subscription = game.Events.Subscribe(observer);

        await observer.Completed.Task.WaitAsync(
            TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SubmitAsync_SlowObserverDoesNotBlockCommandsAndLateSubscriberGetsNoReplay()
    {
        var registry = new CommandHandlerRegistry();
        registry.Register<PublishCommand, int>(new PublishingHandler());

        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
        using var callbackStarted = new ManualResetEventSlim();
        using var releaseCallback = new ManualResetEventSlim();
        var blockingObserver = new BlockingObserver(
            callbackStarted, releaseCallback, TestContext.Current.CancellationToken);
        using var firstSubscription = game.Events.Subscribe(blockingObserver);

        try
        {
            await game.SubmitAsync(
                new PublishCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken);
            Assert.True(callbackStarted.Wait(
                TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

            var lateObserver = new RecordingObserver();
            using var lateSubscription = game.Events.Subscribe(lateObserver);

            // The first observer is still blocked, but event delivery is not part of command execution.
            var secondResult = await game.SubmitAsync(
                new PublishCommand(),
                new Actor(ActorKind.Terminal, ""),
                TestContext.Current.CancellationToken).WaitAsync(
                    TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

            Assert.True(secondResult.IsSuccess);
            releaseCallback.Set();

            var received = await lateObserver.Received.Task.WaitAsync(
                TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
            Assert.Equal(2, received.Sequence);
        }
        finally
        {
            releaseCallback.Set();
        }
    }

    private sealed record PublishCommand : ICommand<int>;

    private sealed record TestGameEvent(long Sequence, string Name) : GameEvent(Sequence);

    private sealed record OutcomeCommand(CommandResultStatus Status) : ICommand<int>;

    private sealed class OutcomeHandler : ICommandHandler<OutcomeCommand, int>
    {
        public CommandResult<int> Handle(
            OutcomeCommand command,
            GameState state,
            CommandContext context)
        {
            context.PublishEvent(sequence => new TestGameEvent(sequence, command.Status.ToString()));

            return command.Status switch
            {
                CommandResultStatus.Succeeded => CommandResult<int>.Success(1),
                CommandResultStatus.Rejected => CommandResult<int>.Rejected(
                    "expected-rejection",
                    "The command was rejected."),
                CommandResultStatus.Failed => CommandResult<int>.Failed(
                    "unexpected-failure",
                    "The command failed."),
                _ => throw new ArgumentOutOfRangeException(nameof(command))
            };
        }
    }

    private sealed class PublishingHandler : ICommandHandler<PublishCommand, int>
    {
        public int ExecutionThreadId { get; private set; }

        public CommandResult<int> Handle(
            PublishCommand command,
            GameState state,
            CommandContext context)
        {
            ExecutionThreadId = Environment.CurrentManagedThreadId;
            context.PublishEvent(sequence => new TestGameEvent(sequence, "Published"));
            return CommandResult<int>.Success(1);
        }
    }

    private sealed class CompletionObserver : IObserver<GameEvent>
    {
        public TaskCompletionSource Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
        }

        public void OnError(Exception error) => Completed.TrySetException(error);

        public void OnCompleted() => Completed.TrySetResult();
    }

    private sealed class RecordingObserver : IObserver<GameEvent>
    {
        public ConcurrentQueue<TestGameEvent> Events { get; } = new();

        public TaskCompletionSource<(long Sequence, string Name, int DeliveryThreadId)> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Completed { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value)
        {
            var gameEvent = Assert.IsType<TestGameEvent>(value);
            Events.Enqueue(gameEvent);
            Received.TrySetResult((gameEvent.Sequence, gameEvent.Name, Environment.CurrentManagedThreadId));
        }

        public void OnError(Exception error)
        {
            Received.TrySetException(error);
            Completed.TrySetException(error);
        }

        public void OnCompleted() => Completed.TrySetResult();
    }

    private sealed class BlockingObserver(
        ManualResetEventSlim callbackStarted,
        ManualResetEventSlim releaseCallback,
        CancellationToken cancellationToken) : IObserver<GameEvent>
    {
        public void OnNext(GameEvent value)
        {
            callbackStarted.Set();
            if (!releaseCallback.Wait(TimeSpan.FromSeconds(5), cancellationToken))
                throw new TimeoutException("The test did not release the observer.");
        }

        public void OnError(Exception error)
        {
        }

        public void OnCompleted()
        {
        }
    }
}
