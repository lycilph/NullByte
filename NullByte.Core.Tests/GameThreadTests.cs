using NullByte.Core.Simulation;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Time;

namespace NullByte.Core.Tests;

public sealed class GameThreadTests
{
    [Fact]
    public async Task InvokeAsync_AsyncContinuationRemainsOnGameThread()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5));

        var threadIds = await loop.InvokeAsync(async () =>
        {
            var beforeYield = Environment.CurrentManagedThreadId;
            await Task.Yield();
            return (beforeYield, Environment.CurrentManagedThreadId, loop.IsGameThread);
        }).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(threadIds.beforeYield, threadIds.Item2);
        Assert.True(threadIds.IsGameThread);
    }

    [Fact]
    public async Task SchedulerDelay_ResumesOnGameThread()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5));

        var resumedOnGameThread = await loop.InvokeAsync(async () =>
        {
            var delay = loop.Scheduler.DelayAsync(TimeSpan.FromMilliseconds(100));
            timeProvider.Advance(TimeSpan.FromMilliseconds(100));
            await delay;
            return loop.IsGameThread;
        }).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.True(resumedOnGameThread);
    }

    [Fact]
    public async Task RequestStop_CompletesPendingInvocation()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5));

        var invocation = loop.InvokeAsync(async () =>
        {
            callbackStarted.TrySetResult();
            await callbackGate.Task;
            return 42;
        });

        await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        loop.RequestStop();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invocation);
        await loop.Completion.WaitAsync(TimeSpan.FromSeconds(5));

        callbackGate.TrySetResult();
    }

    [Fact]
    public async Task InvokeAsync_WhenNotStarted_ThrowsInvalidOperationException()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        await Assert.ThrowsAsync<InvalidOperationException>(() => loop.InvokeAsync(() => Task.CompletedTask));
    }

    [Fact]
    public async Task RequestStop_BeforeStart_CompletesWithoutStartingThread()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        loop.RequestStop();

        await loop.Completion.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(loop.IsRunning);
        Assert.Throws<InvalidOperationException>(() => loop.Start());
    }
}
