using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Presentation.Tests.Infrastructure;
using System.IO;

namespace NullByte.Presentation.Tests.Services;

public sealed class GameSaveCoordinatorTests
{
    [Fact]
    public async Task SaveAsync_CapturesActiveGameAndWritesNamedSlot()
    {
        var snapshot = CreateSnapshot();
        var game = new FakeGame(snapshot);
        var session = new GameSession(game);
        var store = new FakeSaveSlotStore();
        var coordinator = CreateCoordinator(session, store);

        await coordinator.SaveAsync("manual-1", TestContext.Current.CancellationToken);

        Assert.Equal("manual-1", store.SavedSlotName);
        Assert.Same(snapshot, store.SavedSnapshot);
        Assert.Equal(TestContentIdentity.Id, game.CapturedContentId);
        Assert.Equal(TestContentIdentity.Version, game.CapturedContentVersion);
    }

    [Fact]
    public async Task LoadAsync_RestoresReplacementBeforeChangingActiveSession()
    {
        var snapshot = CreateSnapshot();
        var original = new FakeGame(snapshot);
        var session = new GameSession(original);
        var store = new FakeSaveSlotStore { SnapshotToLoad = snapshot };
        var factory = new FakeGameFactory();
        var coordinator = CreateCoordinator(session, store, factory);

        await coordinator.LoadAsync("manual-1", TestContext.Current.CancellationToken);

        Assert.NotNull(factory.RestoredState);
        Assert.NotSame(original, session.Current);
        Assert.True(original.IsDisposed);
        Assert.Same(factory.CreatedGame, session.Current);
        Assert.False(factory.CreatedGame!.IsDisposed);
    }

    [Fact]
    public async Task LoadAsync_WhenRestoreFails_LeavesActiveSessionUntouched()
    {
        var original = new FakeGame(CreateSnapshot());
        var session = new GameSession(original);
        var incompatibleSnapshot = CreateSnapshot() with { ContentVersion = "0.9.0" };
        var store = new FakeSaveSlotStore { SnapshotToLoad = incompatibleSnapshot };
        var factory = new FakeGameFactory();
        var coordinator = CreateCoordinator(session, store, factory);

        await Assert.ThrowsAsync<GameSaveRestoreException>(() => coordinator.LoadAsync("manual-1", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Null(factory.CreatedGame);
    }

    [Fact]
    public async Task LoadAsync_WhenSlotReadFails_LeavesActiveSessionUntouched()
    {
        var original = new FakeGame(CreateSnapshot());
        var session = new GameSession(original);
        var store = new FakeSaveSlotStore { LoadException = new IOException("Disk read failed.") };
        var coordinator = CreateCoordinator(session, store);

        await Assert.ThrowsAsync<IOException>(() => coordinator.LoadAsync("manual-1", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
    }

    [Fact]
    public async Task LoadAsync_WhenSnapshotIsMalformed_LeavesActiveSessionUntouched()
    {
        var original = new FakeGame(CreateSnapshot());
        var session = new GameSession(original);
        var malformedSnapshot = CreateSnapshot() with { PlayerMoney = -1m };
        var store = new FakeSaveSlotStore { SnapshotToLoad = malformedSnapshot };
        var factory = new FakeGameFactory();
        var coordinator = CreateCoordinator(session, store, factory);

        await Assert.ThrowsAsync<GameSaveRestoreException>(
            () => coordinator.LoadAsync("manual-1", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Null(factory.CreatedGame);
    }

    [Fact]
    public async Task LoadAsync_WhenRuntimeConstructionFails_LeavesActiveSessionUntouched()
    {
        var original = new FakeGame(CreateSnapshot());
        var session = new GameSession(original);
        var store = new FakeSaveSlotStore { SnapshotToLoad = CreateSnapshot() };
        var factory = new FakeGameFactory { CreateException = new InvalidOperationException("Runtime construction failed.") };
        var coordinator = CreateCoordinator(session, store, factory);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.LoadAsync("manual-1", TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Null(factory.CreatedGame);
    }

    [Fact]
    public async Task LoadAsync_WhenCancelledAfterRuntimeConstruction_DisposesReplacementAndKeepsActiveSession()
    {
        using var cancellation = new CancellationTokenSource();
        var original = new FakeGame(CreateSnapshot());
        var session = new GameSession(original);
        var store = new FakeSaveSlotStore { SnapshotToLoad = CreateSnapshot() };
        var factory = new FakeGameFactory { AfterCreate = cancellation.Cancel };
        var coordinator = CreateCoordinator(session, store, factory);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => coordinator.LoadAsync("manual-1", cancellation.Token));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.NotNull(factory.CreatedGame);
        Assert.True(factory.CreatedGame!.IsDisposed);
    }

    [Fact]
    public async Task SaveAsync_RejectsReservedAutosaveSlot()
    {
        var session = new GameSession(new FakeGame(CreateSnapshot()));
        var coordinator = CreateCoordinator(session, new FakeSaveSlotStore());

        await Assert.ThrowsAsync<ArgumentException>(() => coordinator.SaveAsync("autosave", TestContext.Current.CancellationToken));
    }

    private static GameSaveCoordinator CreateCoordinator(
        IGameSession session,
        FakeSaveSlotStore store,
        FakeGameFactory? factory = null) =>
        new(session, factory ?? new FakeGameFactory(), store, new GameSaveRestorer(new EmptyActivityCatalogProvider()), TestContentIdentity.Provider);

    private static GameSaveSnapshot CreateSnapshot()
    {
        var serverId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            123.45m,
            TimeSpan.FromMinutes(10),
            TimeSpan.FromSeconds(2),
            1200,
            0,
            [new GameSaveServerSnapshot(serverId, "home", 0, 0, 1, 1, 8, true)],
            [],
            TestContentIdentity.Id,
            TestContentIdentity.Version);
    }

    private sealed class FakeGame(GameSaveSnapshot snapshot) : IGame, IGameSaveSnapshotSource
    {
        public bool IsDisposed { get; private set; }
        public string? CapturedContentId { get; private set; }
        public string? CapturedContentVersion { get; private set; }
        public GameDynamicView Current { get; } = new(snapshot.PlayerMoney, 0, ImmutableDictionary<string, double>.Empty, ImmutableDictionary<string, int>.Empty, []);
        public IObservable<GameDynamicView> Views => EmptyObservable<GameDynamicView>.Instance;
        public IObservable<GameEvent> Events => EmptyObservable<GameEvent>.Instance;
        public GameClock Clock { get; } = new(new GameClockRestoreState(
            snapshot.SimulationTime, snapshot.AccumulatedTime, snapshot.SimulationTick, snapshot.SpeedMultiplier));

        public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(
            string contentId,
            string contentVersion,
            CancellationToken cancellationToken = default)
        {
            CapturedContentId = contentId;
            CapturedContentVersion = contentVersion;
            return Task.FromResult(snapshot);
        }

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeGameFactory : IGameFactory
    {
        public RestoredGameState? RestoredState { get; private set; }
        public FakeGame? CreatedGame { get; private set; }
        public Exception? CreateException { get; init; }
        public Action? AfterCreate { get; init; }

        public IGame CreateNewGame() => throw new NotSupportedException();

        public IGame CreateNewGame(NullByte.Domain.Progression.ProgressionMode mode) => throw new NotSupportedException();

        public IGame CreateRestoredGame(RestoredGameState restoredGame)
        {
            if (CreateException is not null)
                throw CreateException;

            RestoredState = restoredGame;
            var server = restoredGame.State.Network.Servers.Single();
            var snapshot = new GameSaveSnapshot(
                restoredGame.State.CreatedAt,
                restoredGame.State.Player.Money,
                restoredGame.Clock.SimulationTime,
                restoredGame.Clock.AccumulatedTime,
                restoredGame.Clock.SimulationTick,
                restoredGame.Clock.SpeedMultiplier,
                [new GameSaveServerSnapshot(
                    server.Id.Value,
                    server.Hostname,
                    server.Money,
                    server.MaximumMoney,
                    server.MinimumSecurity,
                    server.Security,
                    server.RamGb,
                    server.HasRootAccess)],
                [],
                TestContentIdentity.Id,
                TestContentIdentity.Version);
            CreatedGame = new FakeGame(snapshot);
            AfterCreate?.Invoke();
            return CreatedGame;
        }
    }

    private sealed class FakeSaveSlotStore : IGameSaveSlotStore
    {
        public string? SavedSlotName { get; private set; }
        public GameSaveSnapshot? SavedSnapshot { get; private set; }
        public GameSaveSnapshot? SnapshotToLoad { get; init; }
        public Exception? LoadException { get; init; }

        public Task SaveAsync(string slotName, GameSaveSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            SavedSlotName = slotName;
            SavedSnapshot = snapshot;
            return Task.CompletedTask;
        }

        public Task<GameSaveSnapshot> LoadAsync(string slotName, CancellationToken cancellationToken = default)
        {
            if (LoadException is not null)
                throw LoadException;
            return Task.FromResult(SnapshotToLoad ?? throw new FileNotFoundException());
        }

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GameSaveSlotInfo>>([]);

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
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
    private sealed class EmptyActivityCatalogProvider : IActivityCatalogProvider
    {
        public ActivityCatalogDefinition Load() => new([], [], [], []);
    }

}
