using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Runtime;
using System.Reactive.Concurrency;

namespace NullByte.Scripting.Tests.Infrastructure;

internal static class TestRuntime
{
    public static readonly TimeSpan FixedStep = TimeSpan.FromMilliseconds(50);

    public static readonly GameLoopOptions Options = new()
    {
        FixedStep = FixedStep,
        MaxStepsPerIteration = 1024,
        MaxBatchSize = 32
    };

    public static GameRuntime Create(FakeTimeProvider fakeTime) =>
        Create(fakeTime, TestSetup.Starter with { RandomSeed = 0, Mode = GameMode.Freeplay });

    public static GameRuntime Create(FakeTimeProvider fakeTime, GameSetup setup) => new(
        setup,
        Options,
        fakeTime,
        TaskPoolScheduler.Default);
}
