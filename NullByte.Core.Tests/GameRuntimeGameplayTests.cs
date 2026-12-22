using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Reactive.Concurrency;

namespace NullByte.Core.Tests;

public sealed class GameRuntimeGameplayTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FakeClock_ChangingSpeed_CommitsElapsedAtPreviousRate()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 16,
                MaxBatchSize = 8
            },
            fakeTime,
            TaskPoolScheduler.Default);

        await runtime.SendAsync(new EarnMoneyCommand(1m), Actor.System, TestCancellation);

        fakeTime.Advance(TimeSpan.FromMilliseconds(100));
        var changed = await runtime.SendAsync(new SetSimulationSpeedCommand(2), Actor.Ui, TestCancellation);
        Assert.True(changed.IsSuccess);
        Assert.Equal(TimeSpan.FromMilliseconds(100), runtime.Clock.Elapsed);
        Assert.Equal(2d, runtime.Clock.Speed);

        fakeTime.Advance(TimeSpan.FromMilliseconds(100));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.Equal(TimeSpan.FromMilliseconds(300), runtime.Clock.Elapsed);
        Assert.Equal(2d, runtime.Clock.Speed);
    }

    [Fact]
    public async Task FakeClock_Pausing_IgnoresElapsedUntilResumed()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 8,
                MaxBatchSize = 8
            },
            fakeTime,
            TaskPoolScheduler.Default);

        await runtime.SendAsync(new SetPausedCommand(true), Actor.Ui, TestCancellation);
        Assert.True(runtime.Clock.IsPaused);

        fakeTime.Advance(TimeSpan.FromSeconds(5));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);
        Assert.Equal(TimeSpan.Zero, runtime.Clock.Elapsed);

        await runtime.SendAsync(new SetPausedCommand(false), Actor.Ui, TestCancellation);
        fakeTime.Advance(TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.False(runtime.Clock.IsPaused);
        Assert.Equal(TimeSpan.FromMilliseconds(50), runtime.Clock.Elapsed);
    }

    [Fact]
    public async Task FakeClock_HackCompletes_PublishesViewAndEventOffLoop()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0, InitialUnlocks = [UnlockIds.RemoteConnect] },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 8
            },
            fakeTime,
            TaskPoolScheduler.Default);

        var completed = new TaskCompletionSource<(HackCompleted Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is HackCompleted hack)
                completed.TrySetResult((hack, Environment.CurrentManagedThreadId));
        });

        await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        var started = await runtime.SendAsync(new HackCommand(), Actor.Terminal, TestCancellation);
        Assert.True(started.IsSuccess);

        fakeTime.Advance(started.Value!.Duration + TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        var (hackCompleted, threadId) = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.True(hackCompleted.Succeeded);
        Assert.True(hackCompleted.MoneyStolen > 0m);
        Assert.NotEqual(runtime.LoopThreadId, threadId);
        Assert.Empty(runtime.Current.Operations.Active);
        Assert.Equal(hackCompleted.MoneyStolen, runtime.Current.Player.Money);
    }
}
