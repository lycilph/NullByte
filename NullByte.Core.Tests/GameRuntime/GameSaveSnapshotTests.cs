using NullByte.Core.GameRuntime;
using NullByte.Core.Persistence;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Facts;
using NullByte.Domain.Simulation;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSaveSnapshotTests
{
    [Fact]
    public async Task CaptureSaveSnapshot_DuringSimulationStep_KeepsPublishedStateAndPendingTimeTogether()
    {
        var simulation = new BlockingSimulation();
        var game = CreateGame(simulation, fixedStepDuration: TimeSpan.FromMilliseconds(20));

        try
        {
            await simulation.Started.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            // Freeze further elapsed-time accumulation while the first step is held open.
            game.Clock.SetSpeedMultiplier(0);
            var inProgressSnapshot = game.CaptureSaveSnapshot(
                GameSaveContentIdentity.Id,
                GameSaveContentIdentity.Version);

            Assert.Equal(0m, inProgressSnapshot.PlayerMoney);
            Assert.Equal(TimeSpan.Zero, inProgressSnapshot.SimulationTime);
            Assert.Equal(0L, inProgressSnapshot.SimulationTick);
            Assert.True(inProgressSnapshot.AccumulatedTime >= TimeSpan.FromMilliseconds(20));

            simulation.Release.Set();
            await WaitForPublishedMoneyAsync(game, 1m);

            var publishedSnapshot = game.CaptureSaveSnapshot(
                GameSaveContentIdentity.Id,
                GameSaveContentIdentity.Version);

            Assert.Equal(1m, publishedSnapshot.PlayerMoney);
            Assert.Equal(TimeSpan.FromMilliseconds(20), publishedSnapshot.SimulationTime);
            Assert.Equal(1L, publishedSnapshot.SimulationTick);
        }
        finally
        {
            simulation.Release.Set();
            await game.DisposeAsync();
        }
    }

    [Fact]
    public async Task CaptureSaveSnapshot_BetweenTicks_PreservesAccumulatedTimeAndCurrentSpeed()
    {
        var timeProvider = new ManualTimeProvider();
        var game = CreateGame(
            new NoOpSimulation(),
            fixedStepDuration: TimeSpan.FromSeconds(1),
            timeProvider);

        try
        {
            game.Clock.Pause();
            game.Clock.SetSpeedMultiplier(0.5);
            game.Clock.Resume();

            timeProvider.Advance(TimeSpan.FromMilliseconds(100));
            // SetSpeedMultiplier samples elapsed time using the previous speed.
            game.Clock.SetSpeedMultiplier(2);

            var snapshot = game.CaptureSaveSnapshot(
                GameSaveContentIdentity.Id,
                GameSaveContentIdentity.Version);

            Assert.Equal(TimeSpan.Zero, snapshot.SimulationTime);
            Assert.Equal(0L, snapshot.SimulationTick);
            Assert.Equal(TimeSpan.FromMilliseconds(50), snapshot.AccumulatedTime);
            Assert.Equal(2d, snapshot.SpeedMultiplier);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private static Game CreateGame(
        IGameSimulation simulation,
        TimeSpan fixedStepDuration,
        TimeProvider? timeProvider = null)
    {
        var state = new GameState(
            new Player(0),
            new Network(),
            DateTimeOffset.Parse("2026-12-01T00:00:00Z"));

        return new Game(
            state,
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(
                fixedStepDuration: fixedStepDuration,
                timeProvider: timeProvider),
            simulation);
    }

    private static async Task WaitForPublishedMoneyAsync(Game game, decimal expectedMoney)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (game.Current.PlayerMoney < expectedMoney)
            await Task.Delay(1, timeout.Token);
    }

    private sealed class BlockingSimulation : IGameSimulation
    {
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public ManualResetEventSlim Release { get; } = new();

        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime)
        {
            state.Player.AddMoney(1m);
            Started.TrySetResult();

            if (!Release.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The test did not release the simulation step.");

            return [];
        }
    }

    private sealed class NoOpSimulation : IGameSimulation
    {
        public IReadOnlyList<IGameFact> Advance(GameState state, TimeSpan elapsedTime) => [];
    }
}
