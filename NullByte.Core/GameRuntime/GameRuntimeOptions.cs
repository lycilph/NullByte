namespace NullByte.Core.GameRuntime;

/// <summary>
/// Controls command processing and bounded fixed-step simulation work.
/// </summary>
public sealed record GameRuntimeOptions
{
    public GameRuntimeOptions(
        int mailboxCapacity = 256,
        int maximumCommandsPerBatch = 32,
        TimeSpan? fixedStepDuration = null,
        int maximumSimulationStepsPerIteration = 4,
        TimeProvider? timeProvider = null)
    {
        if (mailboxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(mailboxCapacity));

        if (maximumCommandsPerBatch <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumCommandsPerBatch));

        var resolvedFixedStepDuration = fixedStepDuration ?? TimeSpan.FromMilliseconds(50);
        if (resolvedFixedStepDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(fixedStepDuration));

        if (maximumSimulationStepsPerIteration <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumSimulationStepsPerIteration));

        MailboxCapacity = mailboxCapacity;
        MaximumCommandsPerBatch = maximumCommandsPerBatch;
        FixedStepDuration = resolvedFixedStepDuration;
        MaximumSimulationStepsPerIteration = maximumSimulationStepsPerIteration;
        TimeProvider = timeProvider ?? TimeProvider.System;
    }

    public int MailboxCapacity { get; }

    public int MaximumCommandsPerBatch { get; }

    public TimeSpan FixedStepDuration { get; }

    public int MaximumSimulationStepsPerIteration { get; }

    internal TimeProvider TimeProvider { get; }
}
