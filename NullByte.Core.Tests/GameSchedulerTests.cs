using NullByte.Core.Simulation;

namespace NullByte.Core.Tests;

public sealed class GameSchedulerTests
{
    [Fact]
    public async Task DelayAsync_CompletesOnlyWhenProcessedSimulationTimeReachesDeadline()
    {
        var scheduler = new GameScheduler(() => { });
        var delay = scheduler.DelayAsync(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

        scheduler.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(0, scheduler.Update());
        Assert.False(delay.IsCompleted);
        Assert.Equal(TimeSpan.FromMilliseconds(50), scheduler.ProcessedGameTime);

        scheduler.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(1, scheduler.Update());
        await delay;

        Assert.Equal(TimeSpan.FromMilliseconds(100), scheduler.ProcessedGameTime);
    }

    [Fact]
    public async Task Update_WhenMultipleDelaysShareDeadline_CompletesAllOfThem()
    {
        var scheduler = new GameScheduler(() => { });
        var first = scheduler.DelayAsync(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        var second = scheduler.DelayAsync(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);

        scheduler.Advance(TimeSpan.FromMilliseconds(100));

        Assert.Equal(2, scheduler.Update());
        await Task.WhenAll(first, second);
        Assert.Equal(0, scheduler.PendingCount);
    }

    [Fact]
    public async Task Restore_CancelsPendingDelaysAndAlignsProcessedTime()
    {
        var scheduler = new GameScheduler(() => { });
        var pending = scheduler.DelayAsync(TimeSpan.FromHours(1), TestContext.Current.CancellationToken);

        scheduler.Restore(TimeSpan.FromSeconds(30));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        Assert.Equal(TimeSpan.FromSeconds(30), scheduler.ProcessedGameTime);
        Assert.Equal(0, scheduler.PendingCount);
    }

    [Fact]
    public void Advance_WhenStepIsNotPositive_ThrowsArgumentOutOfRangeException()
    {
        var scheduler = new GameScheduler(() => { });

        Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Advance(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => scheduler.Advance(TimeSpan.FromSeconds(-1)));
    }
}
