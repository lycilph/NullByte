using Microsoft.Extensions.Logging.Abstractions;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class GameSaveServiceTests
{
    [Fact]
    public async Task SaveAsync_CapturesActiveSessionAndPassesSnapshotToStore()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(cancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(12));
        await session.SetSpeedMultiplierAsync(3, cancellationToken);
        await CaptureWhenProcessedAsync(session, TimeSpan.FromSeconds(12), cancellationToken);
        var store = new InMemoryGameSaveStore();
        var service = new GameSaveService(session, store);

        var savedSnapshot = await service.SaveAsync(cancellationToken);

        Assert.NotNull(store.SavedSnapshot);
        Assert.Equal(store.SavedSnapshot, savedSnapshot);
        Assert.Equal(1000m, store.SavedSnapshot.PlayerMoney);
        Assert.Equal(TimeSpan.FromSeconds(12), store.SavedSnapshot.ElapsedGameTime);
        Assert.Equal(3, store.SavedSnapshot.SpeedMultiplier);
        Assert.Equal("home", Assert.Single(store.SavedSnapshot.Servers).Hostname);
    }

    [Fact]
    public async Task LoadAsync_RestoresSnapshotIntoActiveSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(cancellationToken);
        var expected = CreateSnapshot();
        var store = new InMemoryGameSaveStore { LoadedSnapshot = expected };
        var service = new GameSaveService(session, store);

        var loadedSnapshot = await service.LoadAsync(cancellationToken);
        Assert.Equal(expected, loadedSnapshot);

        var actual = await session.CaptureSaveSnapshotAsync(cancellationToken);
        AssertSnapshotsEqual(expected, actual);

        timeProvider.Advance(TimeSpan.FromSeconds(2));
        actual = await CaptureWhenProcessedAsync(
            session,
            expected.ElapsedGameTime + TimeSpan.FromSeconds(2 * expected.SpeedMultiplier),
            cancellationToken);
        Assert.Equal(
            expected.ElapsedGameTime + TimeSpan.FromSeconds(2 * expected.SpeedMultiplier),
            actual.ElapsedGameTime);
    }

    [Fact]
    public async Task LoadAsync_WhenStoreFails_LeavesActiveSessionUnchanged()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(cancellationToken);
        var before = await session.CaptureSaveSnapshotAsync(cancellationToken);
        var store = new InMemoryGameSaveStore
        {
            LoadException = new InvalidDataException("The save could not be read.")
        };
        var service = new GameSaveService(session, store);

        await Assert.ThrowsAsync<InvalidDataException>(() => service.LoadAsync(cancellationToken));

        var after = await session.CaptureSaveSnapshotAsync(cancellationToken);
        AssertSnapshotsEqual(before, after);
    }

    [Fact]
    public async Task LoadAsync_WhenSnapshotIsInvalid_LeavesActiveSessionUnchanged()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(cancellationToken);
        var before = await session.CaptureSaveSnapshotAsync(cancellationToken);
        var invalid = CreateSnapshot() with { PlayerMoney = -1m };
        var store = new InMemoryGameSaveStore { LoadedSnapshot = invalid };
        var service = new GameSaveService(session, store);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => service.LoadAsync(cancellationToken));

        var after = await session.CaptureSaveSnapshotAsync(cancellationToken);
        AssertSnapshotsEqual(before, after);
    }

    private static async Task<GameSaveSnapshot> CaptureWhenProcessedAsync(
        GameSession session,
        TimeSpan expectedElapsed,
        CancellationToken cancellationToken)
    {
        var timeout = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        GameSaveSnapshot snapshot;
        do
        {
            snapshot = await session.CaptureSaveSnapshotAsync(cancellationToken);
            if (snapshot.ElapsedGameTime >= expectedElapsed)
                return snapshot;

            await Task.Delay(TimeSpan.FromMilliseconds(10), cancellationToken);
        }
        while (DateTime.UtcNow < timeout);

        throw new TimeoutException($"Simulation did not process {expectedElapsed} within the test timeout.");
    }

    private static GameSaveSnapshot CreateSnapshot()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00Z"),
            4321m,
            TimeSpan.FromSeconds(30),
            4,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId, "remote", 125m, 500m, 2, 3.5, 16, false)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default",
            "1.0.0");
    }

    private static void AssertSnapshotsEqual(GameSaveSnapshot expected, GameSaveSnapshot actual)
    {
        Assert.Equal(expected.CreatedAt, actual.CreatedAt);
        Assert.Equal(expected.PlayerMoney, actual.PlayerMoney);
        Assert.Equal(expected.ElapsedGameTime, actual.ElapsedGameTime);
        Assert.Equal(expected.SpeedMultiplier, actual.SpeedMultiplier);
        Assert.Equal(expected.ContentId, actual.ContentId);
        Assert.Equal(expected.ContentVersion, actual.ContentVersion);
        Assert.Equal(expected.Servers.ToArray(), actual.Servers.ToArray());
        Assert.Equal(expected.Connections.ToArray(), actual.Connections.ToArray());
    }

    private sealed class InMemoryGameSaveStore : IGameSaveStore
    {
        public GameSaveSnapshot? SavedSnapshot { get; private set; }

        public GameSaveSnapshot? LoadedSnapshot { get; init; }

        public Exception? LoadException { get; init; }

        public Task SaveAsync(GameSaveSnapshot snapshot, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SavedSnapshot = snapshot;
            return Task.CompletedTask;
        }

        public Task<GameSaveSnapshot> LoadAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (LoadException is not null)
                return Task.FromException<GameSaveSnapshot>(LoadException);

            return Task.FromResult(LoadedSnapshot
                ?? throw new InvalidOperationException("No test snapshot has been configured."));
        }
    }
}
