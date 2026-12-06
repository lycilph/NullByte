using NullByte.Core.GameRuntime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Domain;
using NullByte.Domain.Simulation;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameSimulationLoopTests
{
    [Fact]
    public async Task GameLoop_AdvancesSimulationOnOwnerThreadInConfiguredFixedSteps()
    {
        var simulation = new RecordingSimulation();
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromMilliseconds(50)),
            simulation);

        try
        {
            var execution = await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            Assert.Equal(TimeSpan.FromMilliseconds(50), execution.Duration);
            Assert.NotEqual(Environment.CurrentManagedThreadId, execution.ThreadId);
            Assert.Equal(TimeSpan.FromMilliseconds(50), game.Clock.SimulationTime);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    [Fact]
    public async Task GameLoop_Pause_StopsSimulationUntilResumed()
    {
        var simulation = new RecordingSimulation();
        var game = new Game(
            GameRuntimeTestFactory.CreateState(),
            new CommandHandlerRegistry(),
            AllowAllActorPolicy.Instance,
            simulation: simulation);

        try
        {
            await simulation.FirstStep.Task.WaitAsync(
                TimeSpan.FromSeconds(5),
                TestContext.Current.CancellationToken);

            game.Clock.Pause();
            var stepCountAtPause = simulation.StepCount;
            await Task.Delay(TimeSpan.FromMilliseconds(150), TestContext.Current.CancellationToken);

            Assert.Equal(stepCountAtPause, simulation.StepCount);

            game.Clock.Resume();
            await simulation.WaitForStepCountAsync(stepCountAtPause + 1);
            Assert.True(simulation.StepCount > stepCountAtPause);
        }
        finally
        {
            await game.DisposeAsync();
        }
    }

    private sealed class RecordingSimulation : IGameSimulation
    {
        private readonly object sync = new();
        private readonly List<TimeSpan> durations = [];

        public TaskCompletionSource<(TimeSpan Duration, int ThreadId)> FirstStep { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public int StepCount
        {
            get
            {
                lock (sync)
                    return durations.Count;
            }
        }

        public void Advance(GameState state, TimeSpan elapsedTime)
        {
            lock (sync)
                durations.Add(elapsedTime);

            FirstStep.TrySetResult((elapsedTime, Environment.CurrentManagedThreadId));
        }

        public async Task WaitForStepCountAsync(int expectedCount)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (StepCount < expectedCount)
                await Task.Delay(10, timeout.Token);
        }
    }
}
