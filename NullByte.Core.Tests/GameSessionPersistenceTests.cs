using Microsoft.Extensions.Logging.Abstractions;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Simulation;

namespace NullByte.Core.Tests;

public sealed class GameSessionPersistenceTests
{
    [Fact]
    public async Task CaptureSaveSnapshotAsync_CapturesStateOnGameThread()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(7));
        await session.SetSpeedMultiplierAsync(2, TestContext.Current.CancellationToken);

        var snapshot = await CaptureWhenProcessedAsync(
            session, TimeSpan.FromSeconds(7), TestContext.Current.CancellationToken);

        Assert.Equal(1000m, snapshot.PlayerMoney);
        Assert.Equal(TimeSpan.FromSeconds(7), snapshot.ElapsedGameTime);
        Assert.Equal(2, snapshot.SpeedMultiplier);
        Assert.Equal("nullbyte.default", snapshot.ContentId);
        Assert.Equal("1.0.0", snapshot.ContentVersion);
        Assert.Single(snapshot.Servers);
        Assert.Equal("home", snapshot.Servers[0].Hostname);
    }

    [Fact]
    public async Task CaptureSaveSnapshotAsync_WhenSimulationHasBacklog_UsesProcessedSimulationTime()
    {
        var timeProvider = new ManualTimeProvider();
        using var stepStarted = new ManualResetEventSlim();
        using var releaseStep = new ManualResetEventSlim();
        var simulation = new BlockingGameSimulation(
            stepStarted, releaseStep, TestContext.Current.CancellationToken);
        await using var session = new GameSession(
            timeProvider,
            NullLoggerFactory.Instance,
            new GameRuntimeContentProviderStub(),
            simulation);

        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(10));

        Assert.True(
            stepStarted.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken),
            "The simulation did not begin processing the elapsed time.",
            TestContext.Current.CancellationToken);
        var captureTask = session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);
        releaseStep.Set();

        var snapshot = await captureTask;

        Assert.True(snapshot.ElapsedGameTime < TimeSpan.FromSeconds(10));

        await session.RestoreSaveSnapshotAsync(snapshot, TestContext.Current.CancellationToken);
        var restoredSession = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);
        var restored = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(snapshot.ElapsedGameTime, restoredSession.ElapsedGameTime);
        Assert.Equal(snapshot.ElapsedGameTime, restored.ElapsedGameTime);
    }

    [Fact]
    public async Task RestoreSaveSnapshotAsync_RestoresClockAndStateAndContinuesRunning()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        var snapshot = new GameSaveSnapshotMapperProxy().CreateSnapshot();

        await session.RestoreSaveSnapshotAsync(snapshot, TestContext.Current.CancellationToken);
        var restored = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(snapshot.CreatedAt, restored.CreatedAt);
        Assert.Equal(snapshot.PlayerMoney, restored.PlayerMoney);
        Assert.Equal(snapshot.ElapsedGameTime, restored.ElapsedGameTime);
        Assert.Equal(snapshot.SpeedMultiplier, restored.SpeedMultiplier);
        Assert.Equal(snapshot.ContentId, restored.ContentId);
        Assert.Equal(snapshot.ContentVersion, restored.ContentVersion);
        Assert.Equal(snapshot.Servers.ToArray(), restored.Servers.ToArray());
        Assert.Equal(snapshot.Connections.ToArray(), restored.Connections.ToArray());
        timeProvider.Advance(TimeSpan.FromSeconds(2));
        var afterAdvance = await CaptureWhenProcessedAsync(
            session, TimeSpan.FromSeconds(38), TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.FromSeconds(38), afterAdvance.ElapsedGameTime);
    }

    [Fact]
    public async Task RestoreSaveSnapshotAsync_WhenContentIdentityDiffers_RejectsWithoutChangingSession()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(
            timeProvider,
            NullLoggerFactory.Instance,
            new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        var before = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);
        var incompatible = before with { ContentVersion = "9.9.9" };

        await Assert.ThrowsAsync<GameSaveCompatibilityException>(
            () => session.RestoreSaveSnapshotAsync(incompatible, TestContext.Current.CancellationToken));

        var after = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(before.ContentId, after.ContentId);
        Assert.Equal(before.ContentVersion, after.ContentVersion);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
        Assert.Equal(before.PlayerMoney, after.PlayerMoney);
        Assert.Equal(before.Servers.ToArray(), after.Servers.ToArray());
        Assert.Equal(before.Connections.ToArray(), after.Connections.ToArray());
    }

    [Fact]
    public async Task RestoreSaveSnapshotAsync_WhenSnapshotIsInvalid_LeavesActiveSessionUnchanged()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        var before = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);
        var invalid = before with { PlayerMoney = -1m };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => session.RestoreSaveSnapshotAsync(invalid, TestContext.Current.CancellationToken));

        var after = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
        Assert.Equal(before.PlayerMoney, after.PlayerMoney);
        Assert.Equal(before.ElapsedGameTime, after.ElapsedGameTime);
        Assert.Equal(before.SpeedMultiplier, after.SpeedMultiplier);
        Assert.Equal(before.Servers.ToArray(), after.Servers.ToArray());
        Assert.Equal(before.Connections.ToArray(), after.Connections.ToArray());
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

    private sealed class BlockingGameSimulation(
        ManualResetEventSlim stepStarted,
        ManualResetEventSlim releaseStep,
        CancellationToken cancellationToken) : IGameSimulation
    {
        private int hasBlocked;

        public void Advance(GameState state, TimeSpan elapsedTime)
        {
            if (Interlocked.Exchange(ref hasBlocked, 1) != 0)
                return;

            stepStarted.Set();
            if (!releaseStep.Wait(TimeSpan.FromSeconds(5), cancellationToken))
                throw new TimeoutException("The test did not release the blocked simulation step.");
        }
    }

    private sealed class GameSaveSnapshotMapperProxy
    {
        public GameSaveSnapshot CreateSnapshot()
        {
            var serverId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
            return new GameSaveSnapshot(
                DateTimeOffset.Parse("2026-11-30T08:00:00Z"),
                4321m,
                TimeSpan.FromSeconds(30),
                4,
                [new GameSaveServerSnapshot(serverId, "home", 0, 0, 1, 1, 8, true)],
                [],
                "nullbyte.default",
                "1.0.0");
        }
    }
}
