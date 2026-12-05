using Microsoft.Extensions.Logging.Abstractions;
using NullByte.Core.GameSessions;
using NullByte.Core.Persistence;
using NullByte.Infrastructure.Persistence;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Persistence;

public sealed class GameSaveSessionIntegrationTests
{
    [Fact]
    public async Task SaveAndLoad_RestoresGameInFreshSession()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        using var directory = new TemporaryDirectory();
        var store = new GameSaveFileStore(
            new GameSaveSerializer(),
            directory.GetFilePath("save.json"));
        var saveTimeProvider = new ManualTimeProvider();

        GameSaveSnapshot expected;
        await using (var originalSession = new GameSession(saveTimeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub()))
        {
            await originalSession.StartNewGameAsync(cancellationToken);
            saveTimeProvider.Advance(TimeSpan.FromSeconds(17));
            await originalSession.SetSpeedMultiplierAsync(2, cancellationToken);
            await CaptureWhenProcessedAsync(originalSession, TimeSpan.FromSeconds(17), cancellationToken);

            var saveService = new GameSaveService(originalSession, store);
            await saveService.SaveAsync(cancellationToken);
            expected = await originalSession.CaptureSaveSnapshotAsync(cancellationToken);
            await originalSession.StopAsync(cancellationToken);
        }

        var loadTimeProvider = new ManualTimeProvider();
        await using var restoredSession = new GameSession(loadTimeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await restoredSession.StartNewGameAsync(cancellationToken);
        var loadService = new GameSaveService(restoredSession, store);

        await loadService.LoadAsync(cancellationToken);

        var actual = await restoredSession.CaptureSaveSnapshotAsync(cancellationToken);
        AssertSnapshotsEqual(expected, actual);

        loadTimeProvider.Advance(TimeSpan.FromSeconds(2));
        actual = await CaptureWhenProcessedAsync(
            restoredSession,
            expected.ElapsedGameTime + TimeSpan.FromSeconds(2 * expected.SpeedMultiplier),
            cancellationToken);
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

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => Interlocked.Read(ref timestamp);

        public void Advance(TimeSpan elapsed)
        {
            if (elapsed < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(elapsed));

            Interlocked.Add(ref timestamp, elapsed.Ticks);
        }
    }
}
