namespace NullByte.Core.GameRuntime;

/// <summary>
/// Controls the bounded command mailbox and the maximum work performed in one batch.
/// </summary>
public sealed record GameRuntimeOptions
{
    public GameRuntimeOptions(int mailboxCapacity = 256, int maximumCommandsPerBatch = 32)
    {
        if (mailboxCapacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(mailboxCapacity));

        if (maximumCommandsPerBatch <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumCommandsPerBatch));

        MailboxCapacity = mailboxCapacity;
        MaximumCommandsPerBatch = maximumCommandsPerBatch;
    }

    public int MailboxCapacity { get; }

    public int MaximumCommandsPerBatch { get; }
}
