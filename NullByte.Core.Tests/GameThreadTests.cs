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
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var threadIds = await loop.InvokeAsync(async _ =>
        {
            var beforeYield = Environment.CurrentManagedThreadId;
            await Task.Yield();
            return (beforeYield, Environment.CurrentManagedThreadId, loop.IsGameThread);
        }, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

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
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var resumedOnGameThread = await loop.InvokeAsync(async _ =>
        {
            var delay = loop.Scheduler.DelayAsync(TimeSpan.FromMilliseconds(100));
            timeProvider.Advance(TimeSpan.FromMilliseconds(100));
            await delay;
            return loop.IsGameThread;
        }, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.True(resumedOnGameThread);
    }

    [Fact]
    public async Task SchedulerDelay_DoesNotCompleteAheadOfBackloggedSimulationSteps()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        var processedSteps = 0;
        var delayScheduled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var loop = new GameLoop(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            _ => processedSteps++,
            maxStepsPerUpdate: 1);

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var delayedOperation = loop.InvokeAsync(async _ =>
        {
            var delay = loop.Scheduler.DelayAsync(TimeSpan.FromMilliseconds(100));
            delayScheduled.TrySetResult();
            await delay;
            return (loop.Scheduler.ProcessedGameTime, processedSteps);
        }, TestContext.Current.CancellationToken);
        await delayScheduled.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Make five fixed steps available at once, while allowing only one per loop update.
        timeProvider.Advance(TimeSpan.FromMilliseconds(250));

        var completion = await delayedOperation.WaitAsync(
            TimeSpan.FromSeconds(5),
            TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromMilliseconds(100), completion.ProcessedGameTime);
        Assert.Equal(2, completion.processedSteps);
    }

    [Fact]
    public async Task SchedulerDelay_DoesNotAdvanceWhilePausedOrAtZeroSpeed()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(
            clock,
            new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)),
            _ => { });

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var delay = await loop.InvokeAsync(
            _ => Task.FromResult(loop.Scheduler.DelayAsync(
                TimeSpan.FromMilliseconds(100),
                TestContext.Current.CancellationToken)),
            TestContext.Current.CancellationToken);

        await loop.InvokeAsync(_ =>
        {
            clock.Pause();
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await loop.InvokeAsync(_ => Task.FromResult(loop.Scheduler.ProcessedGameTime), TestContext.Current.CancellationToken);
        Assert.False(delay.IsCompleted);

        await loop.InvokeAsync(_ =>
        {
            clock.Resume();
            clock.SpeedMultiplier = 0;
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await loop.InvokeAsync(_ => Task.FromResult(loop.Scheduler.ProcessedGameTime), TestContext.Current.CancellationToken);
        Assert.False(delay.IsCompleted);

        await loop.InvokeAsync(_ =>
        {
            clock.SpeedMultiplier = 1;
            return Task.CompletedTask;
        }, TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromMilliseconds(100));
        await delay.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var processedTime = await loop.InvokeAsync(
            _ => Task.FromResult(loop.Scheduler.ProcessedGameTime),
            TestContext.Current.CancellationToken);
        Assert.Equal(TimeSpan.FromMilliseconds(100), processedTime);
    }

    [Fact]
    public async Task RequestStop_CancelsPendingGameTimeDelay()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });
        var delayStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackUnwound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var invocation = loop.InvokeAsync(async _ =>
        {
            delayStarted.TrySetResult();
            try
            {
                await loop.Scheduler.DelayAsync(TimeSpan.FromHours(1));
                return true;
            }
            finally
            {
                callbackUnwound.TrySetResult();
            }
        }, TestContext.Current.CancellationToken);

        await delayStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        loop.RequestStop();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invocation);
        Assert.True(invocation.IsCanceled);
        await loop.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await callbackUnwound.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RequestStop_CompletesPendingInvocation()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackUnwound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var invocation = loop.InvokeAsync(async cancellationToken =>
        {
            callbackStarted.TrySetResult();
            try
            {
                await callbackGate.Task.WaitAsync(cancellationToken);
                return 42;
            }
            finally
            {
                callbackUnwound.TrySetResult();
            }
        }, TestContext.Current.CancellationToken);

        await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        loop.RequestStop();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invocation);
        Assert.True(invocation.IsCanceled);
        await loop.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        await callbackUnwound.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task InvokeAsync_CancellationAfterCallbackStarts_ReachesCallbackAndUnwinds()
    {
        var clock = new GameClock(new ManualTimeProvider());
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });
        using var cancellation = new CancellationTokenSource();
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackUnwound = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var invocation = loop.InvokeAsync(async token =>
        {
            callbackStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return true;
            }
            finally
            {
                callbackUnwound.TrySetResult();
            }
        }, cancellation.Token);

        await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => invocation);
        await callbackUnwound.Task.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SchedulerDelay_CancellationRemovesPendingEntryOnNextUpdate()
    {
        var clock = new GameClock(new ManualTimeProvider());
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });
        using var cancellation = new CancellationTokenSource();

        loop.Start();
        await loop.Started.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var pendingCount = await loop.InvokeAsync(async _ =>
        {
            var delay = loop.Scheduler.DelayAsync(TimeSpan.FromHours(1), cancellation.Token);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => delay);
            return loop.Scheduler.PendingCount;
        }, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Equal(0, pendingCount);
    }

    [Fact]
    public async Task InvokeAsync_WhenNotStarted_ThrowsInvalidOperationException()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        await Assert.ThrowsAsync<InvalidOperationException>(() => loop.InvokeAsync(_ => Task.CompletedTask, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task RequestStop_BeforeStart_CompletesWithoutStartingThread()
    {
        var timeProvider = new ManualTimeProvider();
        var clock = new GameClock(timeProvider);
        await using var loop = new GameLoop(clock, new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50)), _ => { });

        loop.RequestStop();

        await loop.Completion.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
        Assert.False(loop.IsRunning);
        Assert.Throws<InvalidOperationException>(() => loop.Start());
    }
}
