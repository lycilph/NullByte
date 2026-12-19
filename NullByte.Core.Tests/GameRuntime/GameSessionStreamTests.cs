using NullByte.Core.GameRuntime;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSessionStreamTests
{
    [Fact]
    public async Task Views_ForwardsActiveGameAndFollowsReplacementWithoutResubscribing()
    {
        var original = new StubGame(1);
        var replacement = new StubGame(2);
        await using var session = new GameSession(original);
        var received = new List<decimal>();
        using var subscription = session.Views.Subscribe(new ListObserver<GameDynamicView>(view => received.Add(view.PlayerMoney)));

        original.PublishView(10);
        await session.ReplaceAsync(replacement);
        replacement.PublishView(20);

        // 10 from the original game, 2 as the seed of the replacement, 20 from the replacement.
        Assert.Equal(new[] { 10m, 2m, 20m }, received);
    }

    [Fact]
    public async Task Views_DoesNotReplayCurrentViewOnInitialSubscription()
    {
        await using var session = new GameSession(new StubGame(5));
        var received = new List<decimal>();

        using var subscription = session.Views.Subscribe(new ListObserver<GameDynamicView>(view => received.Add(view.PlayerMoney)));

        Assert.Empty(received);
    }

    [Fact]
    public async Task Views_DropsNotificationsFromReplacedGame()
    {
        var original = new StubGame(1);
        var replacement = new StubGame(2);
        await using var session = new GameSession(original);
        var received = new List<decimal>();
        using var subscription = session.Views.Subscribe(new ListObserver<GameDynamicView>(view => received.Add(view.PlayerMoney)));

        await session.ReplaceAsync(replacement);
        original.PublishView(99);

        Assert.Equal(new[] { 2m }, received);
        Assert.Equal(0, original.ViewSubscriberCount);
    }

    [Fact]
    public async Task Events_FollowReplacementAndAreNotSeeded()
    {
        var original = new StubGame(1);
        var replacement = new StubGame(2);
        await using var session = new GameSession(original);
        var received = new List<long>();
        using var subscription = session.Events.Subscribe(new ListObserver<GameEvent>(gameEvent => received.Add(gameEvent.Sequence)));

        original.PublishEvent(1);
        await session.ReplaceAsync(replacement);
        replacement.PublishEvent(2);

        Assert.Equal(new long[] { 1, 2 }, received);
    }

    [Fact]
    public async Task Dispose_DetachesFromGameAndStopsDeliveringAfterReplacement()
    {
        var original = new StubGame(1);
        var replacement = new StubGame(2);
        await using var session = new GameSession(original);
        var received = new List<decimal>();
        var subscription = session.Views.Subscribe(new ListObserver<GameDynamicView>(view => received.Add(view.PlayerMoney)));

        subscription.Dispose();
        original.PublishView(10);
        await session.ReplaceAsync(replacement);
        replacement.PublishView(20);

        Assert.Empty(received);
        Assert.Equal(0, original.ViewSubscriberCount);
        Assert.Equal(0, replacement.ViewSubscriberCount);
    }

    [Fact]
    public async Task Views_CompletionOfAGameDoesNotCompleteTheSessionStream()
    {
        var original = new StubGame(1);
        var replacement = new StubGame(2);
        await using var session = new GameSession(original);
        var observer = new ListObserver<GameDynamicView>(_ => { });
        using var subscription = session.Views.Subscribe(observer);

        original.CompleteViews();
        await session.ReplaceAsync(replacement);

        Assert.False(observer.Completed);
    }

    [Fact]
    public async Task Views_ErrorFromActiveGameIsForwardedOnce()
    {
        var game = new StubGame(1);
        await using var session = new GameSession(game);
        var observer = new ListObserver<GameDynamicView>(_ => { });
        using var subscription = session.Views.Subscribe(observer);

        game.FailViews(new InvalidOperationException("boom"));

        Assert.Equal("boom", observer.Error?.Message);
    }

    private sealed class ListObserver<T>(Action<T> onNext) : IObserver<T>
    {
        public bool Completed { get; private set; }
        public Exception? Error { get; private set; }
        public void OnNext(T value) => onNext(value);
        public void OnError(Exception error) => Error = error;
        public void OnCompleted() => Completed = true;
    }

    private sealed class TestStream<T> : IObservable<T>
    {
        private readonly List<IObserver<T>> observers = [];

        public int SubscriberCount => observers.Count;

        public IDisposable Subscribe(IObserver<T> observer)
        {
            observers.Add(observer);
            return new Unsubscriber(this, observer);
        }

        public void Publish(T value)
        {
            foreach (var observer in observers.ToArray())
                observer.OnNext(value);
        }

        public void Complete()
        {
            foreach (var observer in observers.ToArray())
                observer.OnCompleted();
        }

        public void Fail(Exception error)
        {
            foreach (var observer in observers.ToArray())
                observer.OnError(error);
        }

        private sealed class Unsubscriber(TestStream<T> stream, IObserver<T> observer) : IDisposable
        {
            public void Dispose() => stream.observers.Remove(observer);
        }
    }

    private sealed class StubGame(double money) : IGame
    {
        private readonly TestStream<GameDynamicView> views = new();
        private readonly TestStream<GameEvent> events = new();

        public int ViewSubscriberCount => views.SubscriberCount;
        public GameDynamicView Current { get; } = CreateView(money);
        public IObservable<GameDynamicView> Views => views;
        public IObservable<GameEvent> Events => events;
        public GameClock Clock { get; } = new();

        public void PublishView(double value) => views.Publish(CreateView(value));
        public void PublishEvent(long sequence) => events.Publish(new TestEvent(sequence));
        public void CompleteViews() => views.Complete();
        public void FailViews(Exception error) => views.Fail(error);

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private static GameDynamicView CreateView(double value) => new(
            (decimal)value,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty);
    }

    private sealed record TestEvent(long Sequence) : GameEvent(Sequence);
}
