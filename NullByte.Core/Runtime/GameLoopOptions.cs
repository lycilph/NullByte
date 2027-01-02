namespace NullByte.Core.Runtime;

/// <summary>Configuration for the fixed-step simulation loop.</summary>
public sealed record GameLoopOptions
{
    public static GameLoopOptions Default { get; } = new();

    /// <summary>Duration of one simulation step. Defaults to 50 ms.</summary>
    public TimeSpan FixedStep { get; init; } = TimeSpan.FromMilliseconds(50);

    /// <summary>Maximum number of fixed steps run in one loop iteration.</summary>
    public int MaxStepsPerIteration { get; init; } = 8;

    /// <summary>Maximum number of queued commands/queries processed in one batch.</summary>
    public int MaxBatchSize { get; init; } = 64;

    /// <summary>
    /// Optional diagnostics sink for loop timings. Runtimes sharing these options share the
    /// monitor, so recording survives a load or new game.
    /// </summary>
    public GameLoopMonitor? Monitor { get; init; }

    internal void Validate()
    {
        if (FixedStep <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(FixedStep), "The fixed step must be positive.");
        if (MaxStepsPerIteration <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxStepsPerIteration), "The catch-up step limit must be positive.");
        if (MaxBatchSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(MaxBatchSize), "The batch size limit must be positive.");
    }
}
