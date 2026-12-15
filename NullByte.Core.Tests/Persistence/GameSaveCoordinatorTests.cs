using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Persistence.Capture;
using NullByte.Core.Scripting;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.Persistence;

public sealed class GameSaveCoordinatorTests
{
    [Fact]
    public async Task StartNewGameAsync_Freeplay_CreatesAndPersistsSelectedModeBeforeReplacingSession()
    {
        var original = new StubGame();
        var replacement = new CapturingGame(CreateSnapshot() with { ProgressionMode = "Freeplay" });
        var session = new GameSession(original);
        var factory = new StubGameFactory { NewGame = replacement };
        var store = new CapturingSaveSlotStore();
        var coordinator = new GameSaveCoordinator(
            session,
            factory,
            store,
            new GameSaveRestorer(TestActivityCatalogProvider.Instance),
            TestContentIdentity.Provider);

        await coordinator.StartNewGameAsync(ProgressionMode.Freeplay, TestContext.Current.CancellationToken);

        Assert.Equal(ProgressionMode.Freeplay, factory.NewGameMode);
        Assert.Same(replacement, session.Current);
        Assert.True(original.IsDisposed);
        Assert.Equal("Freeplay", Assert.Single(store.Saved).Snapshot.ProgressionMode);
        await session.DisposeAsync();
    }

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

    [Fact]
    public async Task AutosaveAsync_RunningScripts_SavesTheirLaunchRecords()
    {
        var hostId = Guid.NewGuid();
        var session = new GameSession(new CapturingGame(CreateSnapshot()));
        var store = new CapturingSaveSlotStore();
        var scripts = new FakeScriptProcessPersistence
        {
            Running = [new PersistedScriptProcess(hostId, "farm.cx", ["n00dles", "--fast"], 3)]
        };
        var coordinator = CreateCoordinator(session, new StubGameFactory(), CreateSnapshot(), store, scripts);

        await coordinator.AutosaveAsync(TestContext.Current.CancellationToken);

        var saved = Assert.Single(store.Saved).Snapshot;
        var record = Assert.Single(saved.ScriptProcesses);
        Assert.Equal(hostId, record.HostServerId);
        Assert.Equal("farm.cx", record.Filename);
        Assert.Equal(["n00dles", "--fast"], record.Args.ToArray());
        Assert.Equal(3, record.Threads);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task AutosaveAsync_RunningScriptWithStorage_SavesStorageAndId()
    {
        var hostId = Guid.NewGuid();
        var storageId = Guid.NewGuid();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("count", new PersistedScriptValue.Int32Value(3));
        var session = new GameSession(new CapturingGame(CreateSnapshot()));
        var store = new CapturingSaveSlotStore();
        var scripts = new FakeScriptProcessPersistence
        {
            Running =
            [
                new PersistedScriptProcess(hostId, "farm.cx", [], 1) { StorageId = storageId, Storage = storage }
            ]
        };
        var coordinator = CreateCoordinator(session, new StubGameFactory(), CreateSnapshot(), store, scripts);

        await coordinator.AutosaveAsync(TestContext.Current.CancellationToken);

        var record = Assert.Single(Assert.Single(store.Saved).Snapshot.ScriptProcesses);
        Assert.Equal(storageId, record.StorageId);
        Assert.Equal("n00dles", Assert.IsType<PersistedScriptValue.TextValue>(record.Storage["target"]).Value);
        Assert.Equal(3, Assert.IsType<PersistedScriptValue.Int32Value>(record.Storage["count"]).Value);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task AutosaveAsync_NoScriptPersistenceComposed_SavesNoLaunchRecords()
    {
        var session = new GameSession(new CapturingGame(CreateSnapshot()));
        var store = new CapturingSaveSlotStore();
        var coordinator = CreateCoordinator(session, new StubGameFactory(), CreateSnapshot(), store);

        await coordinator.AutosaveAsync(TestContext.Current.CancellationToken);

        Assert.Empty(Assert.Single(store.Saved).Snapshot.ScriptProcesses);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_SnapshotWithScriptProcesses_RestartsThemOnTheReplacementSession()
    {
        var hostId = Guid.NewGuid();
        var replacement = new StubGame();
        var session = new GameSession(new StubGame());
        var scripts = new FakeScriptProcessPersistence();
        var snapshot = CreateSnapshot() with
        {
            ScriptProcesses =
            [
                new(hostId, "farm.cx", ["n00dles"], 2),
                new(hostId, "watch.cx", [], 1)
            ]
        };
        var coordinator = CreateCoordinator(
            session, new StubGameFactory { Replacement = replacement }, snapshot, scripts: scripts);
        scripts.OnBeginRestart = () => scripts.SessionAtRestart = session.Current;

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        var restarted = Assert.Single(scripts.RestartRequests);
        Assert.Equal(["farm.cx", "watch.cx"], restarted.Select(process => process.Filename).ToArray());
        Assert.Equal(hostId, restarted[0].HostServerId);
        Assert.Equal(["n00dles"], restarted[0].Args.ToArray());
        Assert.Equal(2, restarted[0].Threads);
        Assert.Same(replacement, scripts.SessionAtRestart);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_SnapshotWithScriptStorage_RestartsProcessesWithStorageAndId()
    {
        var hostId = Guid.NewGuid();
        var storageId = Guid.NewGuid();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"));
        var session = new GameSession(new StubGame());
        var scripts = new FakeScriptProcessPersistence();
        var snapshot = CreateSnapshot() with
        {
            ScriptProcesses =
            [
                new GameSaveScriptProcessSnapshot(hostId, "farm.cx", [], 1)
                {
                    StorageId = storageId,
                    Storage = storage
                }
            ]
        };
        var coordinator = CreateCoordinator(
            session, new StubGameFactory(), snapshot, scripts: scripts);

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        var restarted = Assert.Single(Assert.Single(scripts.RestartRequests));
        Assert.Equal(storageId, restarted.StorageId);
        Assert.Equal("n00dles", Assert.IsType<PersistedScriptValue.TextValue>(restarted.Storage["target"]).Value);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_SnapshotWithoutScriptProcesses_StartsNothing()
    {
        var session = new GameSession(new StubGame());
        var scripts = new FakeScriptProcessPersistence();
        var coordinator = CreateCoordinator(session, new StubGameFactory(), CreateSnapshot(), scripts: scripts);

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        Assert.Empty(scripts.RestartRequests);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_RestorationFails_DoesNotRestartScripts()
    {
        var session = new GameSession(new StubGame());
        var scripts = new FakeScriptProcessPersistence();
        var snapshot = CreateSnapshot() with
        {
            PlayerMoney = -1m,
            ScriptProcesses = [new(Guid.NewGuid(), "farm.cx", [], 1)]
        };
        var coordinator = CreateCoordinator(session, new StubGameFactory(), snapshot, scripts: scripts);

        await Assert.ThrowsAsync<GameSaveRestoreException>(
            () => coordinator.LoadAsync("slot", TestContext.Current.CancellationToken));

        Assert.Empty(scripts.RestartRequests);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task LoadAsync_ScriptRestartThrows_StillReplacesTheSession()
    {
        var replacement = new StubGame();
        var session = new GameSession(new StubGame());
        var scripts = new FakeScriptProcessPersistence { BeginRestartException = new InvalidOperationException("boom") };
        var snapshot = CreateSnapshot() with
        {
            ScriptProcesses = [new(Guid.NewGuid(), "farm.cx", [], 1)]
        };
        var coordinator = CreateCoordinator(
            session, new StubGameFactory { Replacement = replacement }, snapshot, scripts: scripts);

        await coordinator.LoadAsync("slot", TestContext.Current.CancellationToken);

        Assert.Same(replacement, session.Current);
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
        GameSaveSnapshot snapshot,
        IGameSaveSlotStore? store = null,
        IScriptProcessPersistence? scripts = null) =>
        new(
            session,
            factory,
            store ?? new StubSaveSlotStore(snapshot),
            new GameSaveRestorer(TestActivityCatalogProvider.Instance),
            TestContentIdentity.Provider,
            scriptProcesses: scripts);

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
        public IGame? NewGame { get; init; }
        public ProgressionMode? NewGameMode { get; private set; }
        public Exception? CreateException { get; init; }
        public Action? AfterCreate { get; init; }
        public int CreateRestoredGameCount { get; private set; }

        public IGame CreateNewGame() => throw new NotSupportedException();

        public IGame CreateNewGame(ProgressionMode mode)
        {
            NewGameMode = mode;
            return NewGame ?? throw new InvalidOperationException("No new game was configured.");
        }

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

    private sealed class CapturingSaveSlotStore : IGameSaveSlotStore
    {
        public List<(string Slot, GameSaveSnapshot Snapshot)> Saved { get; } = [];

        public Task SaveAsync(
            string slotName,
            GameSaveSnapshot snapshot,
            CancellationToken cancellationToken = default)
        {
            Saved.Add((slotName, snapshot));
            return Task.CompletedTask;
        }

        public Task<GameSaveSnapshot> LoadAsync(
            string slotName,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GameSaveSlotInfo>>([]);

        public Task DeleteAsync(
            string slotName,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FakeScriptProcessPersistence : IScriptProcessPersistence
    {
        public IReadOnlyList<PersistedScriptProcess> Running { get; init; } = [];
        public Exception? BeginRestartException { get; init; }
        public Action? OnBeginRestart { get; set; }
        public IGame? SessionAtRestart { get; set; }
        public List<IReadOnlyList<PersistedScriptProcess>> RestartRequests { get; } = [];

        public event Action<ScriptRestartOutcome>? ProcessRestartAttempted { add { } remove { } }

        public IReadOnlyList<PersistedScriptProcess> CaptureProcesses() => Running;

        public void BeginRestart(IReadOnlyList<PersistedScriptProcess> processes)
        {
            RestartRequests.Add(processes);
            OnBeginRestart?.Invoke();
            if (BeginRestartException is not null)
                throw BeginRestartException;
        }
    }

    private sealed class CapturingGame(GameSaveSnapshot snapshot) : StubGame, IGameSaveSnapshotSource
    {
        public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(
            string contentId,
            string contentVersion,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(snapshot);
    }

    private class StubGame : IGame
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
