using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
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
        new(Options, setup ?? TestSetup.Starter);

    public static GameSetup ResolveSetup(GameSetup? setup = null) => setup ?? TestSetup.Starter;

    public static GameEngine CreateUnlockedEngine(GameSetup? setup = null) =>
        CreateEngine(ResolveSetup(setup));

    public static GameEngine CreateRestoredEngine(GameSnapshot snapshot, GameSetup? setup = null) =>
        new(Options, setup ?? TestSetup.Starter, snapshot);

    public static void RunSteps(GameEngine engine, int steps)
    {
        for (var step = 0; step < steps; step++)
            Assert.Equal(1, engine.Advance(Options.FixedStep));
    }

    public static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    public static int StepsFor(TimeSpan duration) =>
        (int)Math.Ceiling(duration.Ticks / (double)Options.FixedStep.Ticks);
}
