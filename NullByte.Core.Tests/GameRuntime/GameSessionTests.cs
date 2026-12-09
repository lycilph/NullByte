using System.Collections.Immutable;
using NullByte.Core.GameRuntime;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSessionTests
{
    [Fact]
    public async Task ReplaceAsync_ValidReplacement_NotifiesConsumersBeforeDisposingPreviousGame()
    {
        var original = new StubGame();
        var replacement = new StubGame();
        var session = new GameSession(original);
        IGame? notifiedGame = null;
        session.Changed += game => notifiedGame = game;

        await session.ReplaceAsync(replacement);

        Assert.Same(replacement, session.Current);
        Assert.Same(replacement, notifiedGame);
        Assert.True(original.IsDisposed);
        Assert.False(replacement.IsDisposed);

        await session.DisposeAsync();
        Assert.True(replacement.IsDisposed);
    }

    [Fact]
    public async Task ReplaceAsync_NotificationFailure_DoesNotAbortReplacement()
    {
        var original = new StubGame();
        var replacement = new StubGame();
        var session = new GameSession(original);
        session.Changed += _ => throw new InvalidOperationException("Observer failed.");

        await session.ReplaceAsync(replacement);

        Assert.Same(replacement, session.Current);
        Assert.True(original.IsDisposed);
        Assert.False(replacement.IsDisposed);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task ReplaceAsync_SameGame_DoesNotDisposeActiveGame()
    {
        var game = new StubGame();
        await using var session = new GameSession(game);

        await session.ReplaceAsync(game);

        Assert.Same(game, session.Current);
        Assert.False(game.IsDisposed);
    }

    [Fact]
    public async Task DisposeAsync_CalledMoreThanOnce_DisposesActiveGameOnlyOnce()
    {
        var game = new StubGame();
        var session = new GameSession(game);

        await session.DisposeAsync();
        await session.DisposeAsync();

        Assert.Equal(1, game.DisposeCount);
    }

    private sealed class StubGame : IGame
    {
        public int DisposeCount { get; private set; }
        public bool IsDisposed => DisposeCount > 0;
        public GameDynamicView Current { get; } = new(0, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, ImmutableArray<GameOperationView>.Empty, GameBotnetView.Empty);
        public IObservable<GameDynamicView> Views => EmptyObservable<GameDynamicView>.Instance;
        public IObservable<GameEvent> Events => EmptyObservable<GameEvent>.Instance;
        public GameClock Clock { get; } = new();

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            DisposeCount++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class EmptyObservable<T> : IObservable<T>
    {
        public static EmptyObservable<T> Instance { get; } = new();

        public IDisposable Subscribe(IObserver<T> observer) => EmptySubscription.Instance;
    }

    private sealed class EmptySubscription : IDisposable
    {
        public static EmptySubscription Instance { get; } = new();
        public void Dispose() { }
    }
}
