using Microsoft.Extensions.Logging;
using NullByte.Core.GameSessions;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Time;

namespace NullByte.Core.Tests;

public sealed class GameSessionTests
{
    [Fact]
    public async Task StartNewGameAsync_WhenStarted_CreatesInitialGameState()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);

        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        var snapshot = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1000m, snapshot.PlayerMoney);
        Assert.Equal(1, snapshot.ServerCount);
        Assert.Equal(TimeSpan.Zero, snapshot.ElapsedGameTime);
        Assert.Equal(GameClockState.Running, snapshot.ClockState);
    }

    [Fact]
    public async Task PauseAndResumeAsync_WhenTimeAdvances_ExcludePausedDuration()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await session.PauseAsync(TestContext.Current.CancellationToken);
        var paused = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);

        timeProvider.Advance(TimeSpan.FromSeconds(10));
        await session.ResumeAsync(TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromMilliseconds(500));
        var resumed = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(GameClockState.Paused, paused.ClockState);
        Assert.Equal(TimeSpan.FromSeconds(1), paused.ElapsedGameTime);
        Assert.Equal(GameClockState.Running, resumed.ClockState);
        Assert.Equal(TimeSpan.FromMilliseconds(1500), resumed.ElapsedGameTime);
    }

    [Fact]
    public async Task SetSpeedMultiplierAsync_WhenChanged_AppliesToSubsequentGameTime()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await session.SetSpeedMultiplierAsync(2, TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromMilliseconds(500));

        var snapshot = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromSeconds(2), snapshot.ElapsedGameTime);
        Assert.Equal(2, snapshot.SpeedMultiplier);
    }

    [Fact]
    public async Task ResetAsync_WhenSessionIsRunning_CreatesFreshStateAndResetsClock()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(5));

        await session.ResetAsync(TestContext.Current.CancellationToken);
        var snapshot = await session.GetSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1000m, snapshot.PlayerMoney);
        Assert.Equal(1, snapshot.ServerCount);
        Assert.Equal(TimeSpan.Zero, snapshot.ElapsedGameTime);
        Assert.Equal(GameClockState.Running, snapshot.ClockState);
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenSessionHasStopped_ThrowsInvalidOperationException()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        await session.StopAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => session.GetSnapshotAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartNewGameAsync_WhenSessionAlreadyRunning_ThrowsInvalidOperationException()
    {
        var timeProvider = new ManualTimeProvider();
        using var loggerFactory = LoggerFactory.Create(_ => { });
        using var session = new GameSession(timeProvider, loggerFactory);
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => session.StartNewGameAsync(TestContext.Current.CancellationToken));
    }
}
