using System.Reactive.Concurrency;
using NullByte.Core.Gameplay;
using NullByte.Core.Runtime;

namespace NullByte.Scripting.Tests.Infrastructure;

internal static class TestRuntime
{
    public static readonly TimeSpan FixedStep = TimeSpan.FromMilliseconds(50);

    public static GameRuntime Create(FakeTimeProvider fakeTime) => new(
        GameSetup.Starter with { RandomSeed = 0 },
        new GameLoopOptions
        {
            FixedStep = FixedStep,
            MaxStepsPerIteration = 256,
            MaxBatchSize = 32
        },
        fakeTime,
        TaskPoolScheduler.Default);
}
