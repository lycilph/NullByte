namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>
/// Published when a hack attempt has completed and its resulting state is visible in Current.
/// </summary>
public sealed record HackCompletedEvent(
    long Sequence,
    string TargetHostname,
    bool Succeeded,
    decimal MoneyTransferred,
    double SecurityAfter) : GameEvent(Sequence);
