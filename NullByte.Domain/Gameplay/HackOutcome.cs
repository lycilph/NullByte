namespace NullByte.Domain.Gameplay;

/// <summary>
/// Result of a completed hack attempt. An unsuccessful attempt is still a completed operation.
/// </summary>
public sealed record HackOutcome(bool Succeeded, decimal MoneyTransferred, double SecurityAfter);
