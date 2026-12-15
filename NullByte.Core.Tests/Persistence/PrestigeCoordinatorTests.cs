using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.Narrative;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Persistence;

public sealed class PrestigeCoordinatorTests
{
    [Fact]
    public async Task PrestigeAsync_InstallsQueueAndCarriesOnlyPermanentProgress()
    {
        var homeId = Guid.NewGuid();
        var remoteId = Guid.NewGuid();
        var created = DateTimeOffset.Parse("2026-12-01T10:00:00+01:00");
        var modified = created.AddMinutes(2);
        var currentSnapshot = CreateSnapshot(homeId) with
        {
            PlayerMoney = 987654m,
            CurrentServerId = remoteId,
            DiscoveredServerIds = [homeId, remoteId],
            PurchasedProgramIds = ["brutessh"],
            Files =
            [
                new GameSaveFileSnapshot(homeId, "/keep.txt", "permanent", created, modified),
                new GameSaveFileSnapshot(remoteId, "/discard.txt", "temporary", created, modified)
            ],
            Directories =
            [
                new GameSaveDirectorySnapshot(homeId, "/keep"),
                new GameSaveDirectorySnapshot(remoteId, "/discard")
            ],
            FactionInvited = ["nightwatch"],
            FactionJoined = ["ghostline"],
            FactionReputation = ImmutableDictionary<string, double>.Empty.Add("ghostline", 510),
            FactionFavor = ImmutableDictionary<string, double>.Empty.Add("ghostline", 1),
            InstalledAugmentations = ImmutableDictionary<string, int>.Empty.Add("neural-boost", 1),
            QueuedAugmentations = ["neural-boost"],
            AugmentationInstallCount = 2,
            CompletedDialogueEntryIds = ["topic.completed", "scene.completed"],
            CommittedDialogueChoices =
            [
                new GameSaveDialogueChoiceSetSnapshot("topic.completed", ["reply.topic"]),
                new GameSaveDialogueChoiceSetSnapshot("scene.completed", ["reply.scene"])
            ],
            PendingDialogueSceneIds = ["scene.pending"],
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:discovery:alpha", "discovery.alpha", "act-1", "discovery", "Permanent notice", NarrativeDeliveryScope.Permanent, 1),
                new NarrativeDelivery("run:old:milestone.alpha", "event.alpha", "act-1", "progression", "Run notice", NarrativeDeliveryScope.Run, 2)
            ],
            AcknowledgedNarrativeDeliveryIds = ["permanent:event.previous", "run:old:event.previous"]
        };
        var baselineSnapshot = CreateSnapshot(homeId);
        var original = new SnapshotGame(currentSnapshot);
        var baseline = new SnapshotGame(baselineSnapshot);
        var replacement = new SnapshotGame(baselineSnapshot);
        var session = new GameSession(original);
        var store = new RecordingSaveStore();
        var factory = new PrestigeGameFactory(baseline, replacement);
        var coordinator = CreateCoordinator(session, factory, store);

        await coordinator.PrestigeAsync(TestContext.Current.CancellationToken);

        Assert.Same(replacement, session.Current);
        Assert.True(original.IsDisposed);
        Assert.True(baseline.IsDisposed);
        Assert.Equal(1000m, store.SavedSnapshot!.PlayerMoney);
        Assert.Equal(ImmutableArray<string>.Empty, store.SavedSnapshot.QueuedAugmentations);
        Assert.Empty(store.SavedSnapshot.FactionInvited);
        Assert.Empty(store.SavedSnapshot.FactionJoined);
        Assert.Empty(store.SavedSnapshot.FactionReputation);
        Assert.Equal(2, store.SavedSnapshot.FactionFavor["ghostline"]);
        Assert.Equal(2, store.SavedSnapshot.InstalledAugmentations["neural-boost"]);
        Assert.Equal(3, store.SavedSnapshot.AugmentationInstallCount);
        Assert.Equal("brutessh", Assert.Single(store.SavedSnapshot.PurchasedProgramIds));
        var preservedFile = Assert.Single(store.SavedSnapshot.Files);
        Assert.Equal(homeId, preservedFile.ServerId);
        Assert.Equal("/keep.txt", preservedFile.Path);
        Assert.Equal("permanent", preservedFile.Content);
        Assert.Equal(created, preservedFile.Created);
        Assert.Equal(modified, preservedFile.Modified);
        Assert.Equal("/keep", Assert.Single(store.SavedSnapshot.Directories).Path);
        Assert.Equal<Guid?>(homeId, store.SavedSnapshot.CurrentServerId);
        Assert.Equal(["topic.completed", "scene.completed"], store.SavedSnapshot.CompletedDialogueEntryIds);
        Assert.Equal(2, store.SavedSnapshot.CommittedDialogueChoices.Length);
        Assert.Empty(store.SavedSnapshot.PendingDialogueSceneIds);
        Assert.Equal("permanent:discovery:alpha", Assert.Single(store.SavedSnapshot.PendingNarrativeDeliveries).Id);
        Assert.Equal("permanent:event.previous", Assert.Single(store.SavedSnapshot.AcknowledgedNarrativeDeliveryIds));
        await session.DisposeAsync();
    }

    [Fact]
    public async Task PrestigeAsync_PreservesFreeplayModeAndResetsRunScopedProgress()
    {
        var homeId = Guid.NewGuid();
        var currentSnapshot = CreateSnapshot(homeId) with
        {
            ProgressionMode = "Freeplay",
            CompletedMilestoneIds = [],
            QueuedAugmentations = ["neural-boost"]
        };
        var baselineSnapshot = CreateSnapshot(homeId) with
        {
            ProgressionMode = "Freeplay",
            CompletedMilestoneIds = []
        };
        var original = new SnapshotGame(currentSnapshot);
        var baseline = new SnapshotGame(baselineSnapshot);
        var replacement = new SnapshotGame(baselineSnapshot);
        var session = new GameSession(original);
        var factory = new PrestigeGameFactory(baseline, replacement);
        var store = new RecordingSaveStore();
        var coordinator = CreateCoordinator(session, factory, store);

        await coordinator.PrestigeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ProgressionMode.Freeplay, factory.RequestedMode);
        Assert.Equal("Freeplay", store.SavedSnapshot!.ProgressionMode);
        Assert.NotNull(store.SavedSnapshot.ProgressionRunId);
        Assert.NotEqual(currentSnapshot.ProgressionRunId, store.SavedSnapshot.ProgressionRunId);
        Assert.Empty(store.SavedSnapshot.CompletedMilestoneIds);
        Assert.Same(replacement, session.Current);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task PrestigeAsync_PreservesTutorialModeAndStartsFreshProgressionRun()
    {
        var homeId = Guid.NewGuid();
        var previousRunId = Guid.NewGuid();
        var currentSnapshot = CreateSnapshot(homeId) with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = previousRunId,
            CompletedMilestoneIds = ["tutorial.scan"],
            QueuedAugmentations = ["neural-boost"]
        };
        var baselineSnapshot = CreateSnapshot(homeId);
        var original = new SnapshotGame(currentSnapshot);
        var baseline = new SnapshotGame(baselineSnapshot);
        var replacement = new SnapshotGame(baselineSnapshot);
        var session = new GameSession(original);
        var factory = new PrestigeGameFactory(baseline, replacement);
        var store = new RecordingSaveStore();
        var coordinator = CreateCoordinator(session, factory, store);

        await coordinator.PrestigeAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ProgressionMode.Tutorial, factory.RequestedMode);
        Assert.Equal("Tutorial", store.SavedSnapshot!.ProgressionMode);
        Assert.NotNull(store.SavedSnapshot.ProgressionRunId);
        Assert.NotEqual(previousRunId, store.SavedSnapshot.ProgressionRunId);
        Assert.Empty(store.SavedSnapshot.CompletedMilestoneIds);
        Assert.Same(replacement, session.Current);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task PrestigeAsync_WithoutQueuedAugmentations_LeavesCurrentSessionUntouched()
    {
        var original = new SnapshotGame(CreateSnapshot(Guid.NewGuid()));
        var session = new GameSession(original);
        var factory = new PrestigeGameFactory(new SnapshotGame(CreateSnapshot(Guid.NewGuid())), new SnapshotGame(CreateSnapshot(Guid.NewGuid())));
        var coordinator = CreateCoordinator(session, factory, new RecordingSaveStore());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => coordinator.PrestigeAsync(TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.Equal(0, factory.NewGameCount);
        await session.DisposeAsync();
    }

    [Fact]
    public async Task PrestigeAsync_WhenAutosaveFails_LeavesCurrentSessionUntouched()
    {
        var homeId = Guid.NewGuid();
        var original = new SnapshotGame(CreateSnapshot(homeId) with { QueuedAugmentations = ["neural-boost"] });
        var baseline = new SnapshotGame(CreateSnapshot(homeId));
        var replacement = new SnapshotGame(CreateSnapshot(homeId));
        var session = new GameSession(original);
        var store = new RecordingSaveStore { SaveException = new IOException("Disk full.") };
        var factory = new PrestigeGameFactory(baseline, replacement);
        var coordinator = CreateCoordinator(session, factory, store);

        await Assert.ThrowsAsync<IOException>(
            () => coordinator.PrestigeAsync(TestContext.Current.CancellationToken));

        Assert.Same(original, session.Current);
        Assert.False(original.IsDisposed);
        Assert.True(baseline.IsDisposed);
        Assert.True(replacement.IsDisposed);
        await session.DisposeAsync();
    }

    private static GameSaveCoordinator CreateCoordinator(
        IGameSession session,
        IGameFactory factory,
        IGameSaveSlotStore store) =>
        new(
            session,
            factory,
            store,
            new GameSaveRestorer(TestActivityCatalogProvider.Instance),
            TestContentIdentity.Provider);

    private static GameSaveSnapshot CreateSnapshot(Guid homeId)
    {
        var server = new GameSaveServerSnapshot(
            homeId, "home", 0m, 1_000_000m, 1, 1, 8, true);
        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-11T12:00:00+01:00"),
            1000m,
            TimeSpan.Zero,
            TimeSpan.Zero,
            0,
            1,
            [server],
            [],
            TestContentIdentity.Id,
            TestContentIdentity.Version)
        {
            HomeServerId = homeId,
            CurrentServerId = homeId,
            DiscoveredServerIds = [homeId],
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            PlayerWorkingDirectory = "/"
        };
    }

    private sealed class PrestigeGameFactory(SnapshotGame baseline, SnapshotGame replacement) : IGameFactory
    {
        public int NewGameCount { get; private set; }
        public ProgressionMode? RequestedMode { get; private set; }

        public IGame CreateNewGame(ProgressionMode mode)
        {
            RequestedMode = mode;
            baseline.SetSnapshot(baseline.Snapshot with
            {
                ProgressionMode = mode.ToString(),
                ProgressionRunId = Guid.NewGuid(),
                CompletedMilestoneIds = []
            });
            return CreateNewGame();
        }

        public IGame CreateNewGame()
        {
            NewGameCount++;
            return baseline;
        }

        public IGame CreateRestoredGame(RestoredGameState restoredGame) => replacement;
    }

    private sealed class RecordingSaveStore : IGameSaveSlotStore
    {
        public GameSaveSnapshot? SavedSnapshot { get; private set; }
        public Exception? SaveException { get; init; }

        public Task SaveAsync(string slotName, GameSaveSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            if (SaveException is not null)
                throw SaveException;
            SavedSnapshot = snapshot;
            return Task.CompletedTask;
        }

        public Task<GameSaveSnapshot> LoadAsync(string slotName, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<GameSaveSlotInfo>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<GameSaveSlotInfo>>([]);

        public Task DeleteAsync(string slotName, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class SnapshotGame(GameSaveSnapshot snapshot) : IGame, IGameSaveSnapshotSource
    {
        public bool IsDisposed { get; private set; }
        public GameSaveSnapshot Snapshot { get; private set; } = snapshot;
        public void SetSnapshot(GameSaveSnapshot value) => Snapshot = value;

        public GameDynamicView Current { get; } = new(
            0, 0, ImmutableDictionary<string, double>.Empty,
            ImmutableDictionary<string, int>.Empty, ImmutableArray<GameOperationView>.Empty);
        public IObservable<GameDynamicView> Views => EmptyObservable<GameDynamicView>.Instance;
        public IObservable<GameEvent> Events => EmptyObservable<GameEvent>.Instance;
        public GameClock Clock { get; } = new();

        public Task<GameSaveSnapshot> CaptureSaveSnapshotAsync(
            string contentId, string contentVersion, CancellationToken cancellationToken = default) =>
            Task.FromResult(Snapshot with { ContentId = contentId, ContentVersion = contentVersion });

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command, Actor actor, CancellationToken cancellationToken = default) =>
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
