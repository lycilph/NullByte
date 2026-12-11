namespace NullByte.Core.Gameplay;

/// <summary>
/// Immutable application-facing result of a completed hack attempt.
/// </summary>
public sealed record HackResult(
    bool Succeeded,
    decimal MoneyTransferred,
    double SecurityAfter,
    string TargetHostname);
