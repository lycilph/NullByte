using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Persistence;

public sealed class GameSaveCoordinatorTests
{
    [Fact]
    public async Task LoadAsync_MalformedSave_LeavesActiveSessionUntouched()
    {
        var original = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory();
        var coordinator = CreateCoordinator(session, factory, CreateSnapshot() with { PlayerMoney = -1m });

        await Assert.ThrowsAsync<GameSaveRestoreException>(
            () => coordinator.LoadAsync("slot", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Equal(0, factory.CreateRestoredGameCount);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_ContentIdentityMismatch_LeavesActiveSessionUntouched()
    {
        var original = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory();
        var coordinator = CreateCoordinator(
            session,
            factory,
            CreateSnapshot() with { ContentVersion = "2.0.0" });

        await Assert.ThrowsAsync<GameSaveRestoreException>(
            () => coordinator.LoadAsync("slot", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Equal(0, factory.CreateRestoredGameCount);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_RuntimeConstructionFails_LeavesActiveSessionUntouched()
    {
        var original = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory
        {
            CreateException = new InvalidOperationException("Runtime construction failed.")
        };
        var coordinator = CreateCoordinator(session, factory, CreateSnapshot());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.LoadAsync("slot", TestContext.Current.CancellationToken));

        Assert.Equal("Runtime construction failed.", exception.Message);
        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_ValidSave_ReplacesSessionAndDisposesPreviousGame()
    {
        var original = new StubGame();
        var replacement = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory { Replacement = replacement };
        var coordinator = CreateCoordinator(session, factory, CreateSnapshot());

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        Assert.Same(replacement, session.Current);
        Assert.True(original.IsDisposed);
        Assert.False(replacement.IsDisposed);
        await session.DisposeAsync();
        Assert.True(replacement.IsDisposed);
    }

    [Fact]
    public async Task LoadAsync_CancelledAfterRuntimeConstruction_DoesNotReplaceSessionAndDisposesReplacement()
    {
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        var original = new StubGame();
        var replacement = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory
        {
            Replacement = replacement,
            AfterCreate = cancellation.Cancel
        };
        var coordinator = CreateCoordinator(session, factory, CreateSnapshot());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => coordinator.LoadAsync("slot", cancellation.Token));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.True(replacement.IsDisposed);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_ProviderReportsNewerContent_RejectsOlderSave()
    {
        var original = new StubGame();
        var session = new GameSession(original);
        var factory = new StubGameFactory();
        var coordinator = new GameSaveCoordinator(
            session,
            factory,
            new StubSaveSlotStore(CreateSnapshot()),
            new GameSaveRestorer(TestActivityCatalogProvider.Instance),
            new FixedIdentityProvider(new GameContentIdentity(TestContentIdentity.Id, "2.0.0")));

        await Assert.ThrowsAsync<GameSaveRestoreException>(
            () => coordinator.LoadAsync("slot", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.Equal(0, factory.CreateRestoredGameCount);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_ProviderReportsNewerContentWithMigration_RestoresOlderSave()
    {
        var session = new GameSession(new StubGame());
        var factory = new StubGameFactory();
        var coordinator = new GameSaveCoordinator(
            session,
            factory,
            new StubSaveSlotStore(CreateSnapshot()),
            new GameSaveRestorer([new UpgradeMigration()], TestActivityCatalogProvider.Instance),
            new FixedIdentityProvider(new GameContentIdentity(TestContentIdentity.Id, "2.0.0")));

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        Assert.Equal(1, factory.CreateRestoredGameCount);
        await session.DisposeAsync();
    }

    private sealed class FixedIdentityProvider(GameContentIdentity identity) : IGameContentIdentityProvider
    {
        public GameContentIdentity Load() => identity;
    }

    private sealed class UpgradeMigration : IGameSaveMigration
    {
        public string ContentId => TestContentIdentity.Id;
        public string FromVersion => TestContentIdentity.Version;
        public string ToVersion => "2.0.0";
        public GameSaveSnapshot Migrate(GameSaveSnapshot snapshot) => snapshot;
    }

    private static GameSaveCoordinator CreateCoordinator(
        IGameSession session,
        IGameFactory factory,
        GameSaveSnapshot snapshot) =>
        new(session, factory, new StubSaveSlotStore(snapshot), new GameSaveRestorer(TestActivityCatalogProvider.Instance), TestContentIdentity.Provider);

    private static GameSaveSnapshot CreateSnapshot() =>
        new(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            100m,
            TimeSpan.FromMinutes(1),
            TimeSpan.Zero,
            60,
            1,
            ImmutableArray<GameSaveServerSnapshot>.Empty,
            ImmutableArray<GameSaveConnectionSnapshot>.Empty,
            TestContentIdentity.Id,
            TestContentIdentity.Version);

    private sealed class StubGameFactory : IGameFactory
    {
        public IGame? Replacement { get; init; }
        public Exception? CreateException { get; init; }
        public Action? AfterCreate { get; init; }
        public int CreateRestoredGameCount { get; private set; }

        public IGame CreateNewGame() => throw new NotSupportedException();

        public IGame CreateRestoredGame(RestoredGameState restoredGame)
        {
            CreateRestoredGameCount++;
            if (CreateException is not null)
                throw CreateException;

            var game = Replacement ?? new StubGame();
            AfterCreate?.Invoke();
            return game;
        }
    }

    private sealed class StubSaveSlotStore(GameSaveSnapshot snapshot) : IGameSaveSlotStore
    {
        public Task SaveAsync(
            string slotName,
            GameSaveSnapshot saveSnapshot,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<GameSaveSnapshot> LoadAsync(
            string slotName,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GameSaveSlotInfo>>([]);

        public Task DeleteAsync(
            string slotName,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class StubGame : IGame
    {
        public bool IsDisposed { get; private set; }
        public GameDynamicView Current { get; } = new(
            0,
            0,
            ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty,
            ImmutableArray<GameOperationView>.Empty);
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
            IsDisposed = true;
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
