using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Reactive.Concurrency;

namespace NullByte.Core.Tests;

public sealed class GameRuntimeTests
{
    private static readonly GameLoopOptions TestOptions = new()
    {
        FixedStep = TimeSpan.FromHours(1),
        MaxStepsPerIteration = 1,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendAsync_EarnMoneyFromCallerThread_UpdatesCurrentOnOwnerThread()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        var callerThreadId = Environment.CurrentManagedThreadId;

        var result = await runtime.SendAsync(new EarnMoneyCommand(10m, "test"), Actor.Ui, TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Equal(10m, result.Value);
        Assert.Equal(10m, runtime.Current.Player.Money);
        Assert.NotEqual(callerThreadId, runtime.LoopThreadId);
    }

    [Fact]
    public async Task QueryAsync_GetMoney_ReturnsCurrentBalance()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        await runtime.SendAsync(new EarnMoneyCommand(4.25m), Actor.Ui, TestCancellation);

        var balance = await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.Equal(4.25m, balance);
    }

    [Fact]
    public async Task Views_WhenCommandCompletes_DeliversSnapshotOffLoopThread()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        var received = new TaskCompletionSource<(GameView View, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Views.Subscribe(view =>
            received.TrySetResult((view, Environment.CurrentManagedThreadId)));

        await runtime.SendAsync(new EarnMoneyCommand(7m), Actor.Ui, TestCancellation);
        var (view, threadId) = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal(7m, view.Player.Money);
        Assert.NotEqual(runtime.LoopThreadId, threadId);
    }

    [Fact]
    public async Task Events_WhenCommandEmitsEvent_DeliversSequencedEventOffLoopThread()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        var received = new TaskCompletionSource<(GameEvent Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
            received.TrySetResult((gameEvent, Environment.CurrentManagedThreadId)));

        await runtime.SendAsync(new EarnMoneyCommand(9m, "test"), Actor.Ui, TestCancellation);
        var (gameEvent, threadId) = await received.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        var earned = Assert.IsType<MoneyEarned>(gameEvent);
        Assert.Equal(1, earned.Sequence);
        Assert.Equal(9m, earned.Amount);
        Assert.NotEqual(runtime.LoopThreadId, threadId);
    }

    [Fact]
    public async Task SendAsync_CancelledBeforeEnqueue_ReturnsCancelledTaskWithoutMutation()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            runtime.SendAsync(new EarnMoneyCommand(5m), Actor.Ui, cancellation.Token));
        Assert.Equal(0m, await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation));
    }

    [Fact]
    public async Task Dispose_StopsLoopAndCompletesStreams()
    {
        var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        var viewsCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var eventsCompleted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        runtime.Views.Subscribe(_ => { }, () => viewsCompleted.TrySetResult(true));
        runtime.Events.Subscribe(_ => { }, () => eventsCompleted.TrySetResult(true));

        runtime.Dispose();

        await viewsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await eventsCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Throws<ObjectDisposedException>(() =>
        {
            _ = runtime.SendAsync(new EarnMoneyCommand(1m), Actor.Ui, TestCancellation);
        });
    }

    [Fact]
    public async Task FakeClock_ElapsedTime_RunsDueFixedStepsAndPublishesElapsedClock()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 4,
                MaxBatchSize = 8
            },
            fakeTime,
            TaskPoolScheduler.Default);

        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);

        fakeTime.Advance(TimeSpan.FromMilliseconds(150));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);

        Assert.Equal(TimeSpan.FromMilliseconds(150), runtime.Clock.Elapsed);
        Assert.Equal(1d, runtime.Clock.Speed);
        Assert.False(runtime.Clock.IsPaused);

        fakeTime.Advance(TimeSpan.FromMilliseconds(20));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);
        Assert.Equal(TimeSpan.FromMilliseconds(150), runtime.Clock.Elapsed);

        fakeTime.Advance(TimeSpan.FromMilliseconds(30));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);
        Assert.Equal(TimeSpan.FromMilliseconds(200), runtime.Clock.Elapsed);
    }

    [Fact]
    public async Task FakeClock_LargeJump_CapsCatchUpAtMaxStepsPerIteration()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 2,
                MaxBatchSize = 8
            },
            fakeTime,
            TaskPoolScheduler.Default);

        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);

        fakeTime.Advance(TimeSpan.FromSeconds(10));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);
        Assert.Equal(TimeSpan.FromMilliseconds(100), runtime.Clock.Elapsed);

        fakeTime.Advance(TimeSpan.FromMilliseconds(49));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);
        Assert.Equal(TimeSpan.FromMilliseconds(100), runtime.Clock.Elapsed);

        fakeTime.Advance(TimeSpan.FromMilliseconds(1));
        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);
        Assert.Equal(TimeSpan.FromMilliseconds(150), runtime.Clock.Elapsed);
    }

    [Fact]
    public async Task SendAsync_MoreCommandsThanBatchSize_ExecutesFifoAcrossBatches()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        var tasks = new List<Task<CommandResult<decimal>>>();
        for (var amount = 1; amount <= 5; amount++)
            tasks.Add(runtime.SendAsync(new EarnMoneyCommand(amount), Actor.Ui, TestCancellation));

        var results = await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal([1m, 3m, 6m, 10m, 15m], results.Select(result => result.Value));
    }

    [Fact]
    public async Task QueryAsync_QueuedAfterCommand_ObservesAcceptedMutation()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);

        var send = runtime.SendAsync(new EarnMoneyCommand(5m), Actor.Ui, TestCancellation);
        var balance = await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation)
            .WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);

        Assert.Equal(5m, balance);
        Assert.Equal(5m, (await send).Value);
    }

    [Fact]
    public async Task SendAsync_WhenEventObserverBlocks_CompletesWithoutWaitingForObserver()
    {
        using var runtime = new GameRuntime(TestSetup.Starter, TestOptions);
        using var gate = new ManualResetEventSlim(false);
        using var entered = new ManualResetEventSlim(false);
        using var subscription = runtime.Events.Subscribe(_ =>
        {
            entered.Set();
            gate.Wait(TimeSpan.FromSeconds(10));
        });

        try
        {
            var send = runtime.SendAsync(new EarnMoneyCommand(1m), Actor.Ui, TestCancellation);
            await send.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
            Assert.True(entered.Wait(TimeSpan.FromSeconds(5), TestCancellation));
        }
        finally
        {
            gate.Set();
        }
    }
}
