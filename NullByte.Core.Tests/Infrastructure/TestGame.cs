using NullByte.Core.Gameplay;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;

namespace NullByte.Core.Tests.Infrastructure;

internal static class TestGame
{
    public static readonly GameLoopOptions Options = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 4,
        MaxBatchSize = 16
    };

    public static GameEngine CreateEngine(GameSetup? setup = null) =>
        new(Options, setup ?? GameSetup.Starter);

    public static GameEngine CreateRestoredEngine(GameSnapshot snapshot, GameSetup? setup = null) =>
        new(Options, setup ?? GameSetup.Starter, snapshot);

    public static void RunSteps(GameEngine engine, int steps)
    {
        for (var step = 0; step < steps; step++)
            Assert.Equal(1, engine.Advance(Options.FixedStep));
    }
}
