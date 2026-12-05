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

        await using var game = new Game(GameRuntimeTestFactory.CreateState(), registry);
        var observer = new RecordingObserver();
        using var subscription = game.Events.Subscribe(observer);

        var result = await game.SubmitAsync(
            new PublishCommand(),
            new Actor(ActorKind.Terminal, ""));

        Assert.True(result.IsSuccess);
        var received = await observer.Received.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(1, received.Sequence);
        Assert.NotEqual(handler.ExecutionThreadId, received.DeliveryThreadId);
    }

    private sealed record PublishCommand : ICommand<int>;

    private sealed record TestGameEvent(long Sequence) : GameEvent(Sequence);

    private sealed class PublishingHandler : ICommandHandler<PublishCommand, int>
    {
        public int ExecutionThreadId { get; private set; }

        public CommandResult<int> Handle(
            PublishCommand command,
            GameState state,
            CommandContext context)
        {
            ExecutionThreadId = Environment.CurrentManagedThreadId;
            context.PublishEvent(sequence => new TestGameEvent(sequence));
            return CommandResult<int>.Success(1);
        }
    }

    private sealed class RecordingObserver : IObserver<GameEvent>
    {
        public TaskCompletionSource<(long Sequence, int DeliveryThreadId)> Received { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void OnNext(GameEvent value) =>
            Received.TrySetResult((value.Sequence, Environment.CurrentManagedThreadId));

        public void OnError(Exception error) => Received.TrySetException(error);

        public void OnCompleted()
        {
        }
    }
}
