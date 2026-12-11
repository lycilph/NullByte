namespace NullByte.ScriptApi;

/// <summary>
/// Immutable script-facing result of a completed hack attempt.
/// </summary>
public sealed record ScriptHackResult(
    bool Succeeded,
    decimal MoneyTransferred,
    double SecurityAfter,
    string TargetHostname = "");
