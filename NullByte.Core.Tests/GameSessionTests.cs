using Microsoft.Extensions.Logging.Abstractions;
using NullByte.Core.Content;
using NullByte.Core.GameSessions;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Time;
using NullByte.Domain;
using NullByte.Domain.Simulation;

namespace NullByte.Core.Tests;

public sealed class GameSessionTests
{
    [Fact]
    public async Task StartNewGameAsync_WhenStarted_CreatesInitialGameState()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());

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
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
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
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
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
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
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
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        await session.StopAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => session.GetSnapshotAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartNewGameAsync_WhenSessionAlreadyRunning_ThrowsInvalidOperationException()
    {
        var timeProvider = new ManualTimeProvider();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => session.StartNewGameAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DisposeAsync_WhenSessionIsRunning_StopsSessionAndPreventsFurtherUse()
    {
        var timeProvider = new ManualTimeProvider();
        var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub());
        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        await session.DisposeAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => session.StartNewGameAsync(TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => session.GetSnapshotAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task StartNewGameAsync_UsesAuthoredNetworkAndContentIdentity()
    {
        var content = new GameRuntimeContent(
            "nullbyte.test",
            "2.0.0",
            [
                new GameRuntimeServerDefinition("home", 0m, 0m, 1, 1, 8, true),
                new GameRuntimeServerDefinition("remote", 500m, 125m, 2, 3, 16, false)
            ],
            [new GameRuntimeConnectionDefinition("home", "remote")]);
        await using var session = new GameSession(
            new ManualTimeProvider(),
            NullLoggerFactory.Instance,
            new GameRuntimeContentProviderStub(content));

        await session.StartNewGameAsync(TestContext.Current.CancellationToken);

        var snapshot = await session.CaptureSaveSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal("nullbyte.test", snapshot.ContentId);
        Assert.Equal("2.0.0", snapshot.ContentVersion);
        Assert.Equal(2, snapshot.Servers.Length);
        Assert.Contains(snapshot.Servers, server => server.Hostname == "remote" && server.Money == 125m);
        Assert.Single(snapshot.Connections);
    }

    [Fact]
    public async Task GameLoop_WhenFixedStepIsAvailable_AdvancesDomainOnGameThread()
    {
        var timeProvider = new ManualTimeProvider();
        var simulation = new RecordingGameSimulation();
        await using var session = new GameSession(timeProvider, NullLoggerFactory.Instance, new GameRuntimeContentProviderStub(), simulation);

        await session.StartNewGameAsync(TestContext.Current.CancellationToken);
        timeProvider.Advance(TimeSpan.FromMilliseconds(50));

        var invocation = await simulation.Advanced.Task.WaitAsync(
            TimeSpan.FromSeconds(2),
            TestContext.Current.CancellationToken);

        Assert.Equal(TimeSpan.FromMilliseconds(50), invocation.ElapsedTime);
        Assert.NotNull(invocation.State);
        Assert.NotEqual(Environment.CurrentManagedThreadId, invocation.ThreadId);
    }

    [Fact]
    public async Task GameSession_WhenSimulationCallsBackIntoSession_CompletesWithoutDeadlock()
    {
        var timeProvider = new ManualTimeProvider();
        GameSession? session = null;
        var simulation = new ReentrantGameSimulation(() =>
            session!.GetSnapshotAsync(TestContext.Current.CancellationToken));
        session = new GameSession(
            timeProvider,
            NullLoggerFactory.Instance,
            new GameRuntimeContentProviderStub(),
            simulation);
        await using (session)
        {
            await session.StartNewGameAsync(TestContext.Current.CancellationToken);
            timeProvider.Advance(TimeSpan.FromMilliseconds(50));

            var snapshot = await simulation.Snapshot.Task.WaitAsync(
                TimeSpan.FromSeconds(2),
                TestContext.Current.CancellationToken);

            Assert.Equal(1000m, snapshot.PlayerMoney);
            Assert.Equal(1, snapshot.ServerCount);
        }
    }

    private sealed class RecordingGameSimulation : IGameSimulation
    {
        public TaskCompletionSource<SimulationInvocation> Advanced { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Advance(GameState state, TimeSpan elapsedTime)
        {
            Advanced.TrySetResult(new SimulationInvocation(
                state,
                elapsedTime,
                Environment.CurrentManagedThreadId));
        }
    }

    private sealed class ReentrantGameSimulation(Func<Task<GameSessionSnapshot>> getSnapshot) : IGameSimulation
    {
        public TaskCompletionSource<GameSessionSnapshot> Snapshot { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Advance(GameState state, TimeSpan elapsedTime)
        {
            try
            {
                Snapshot.TrySetResult(getSnapshot().GetAwaiter().GetResult());
            }
            catch (Exception exception)
            {
                Snapshot.TrySetException(exception);
            }
        }
    }

    private sealed record SimulationInvocation(GameState State, TimeSpan ElapsedTime, int ThreadId);
}
