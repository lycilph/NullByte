namespace NullByte.ScriptApi;

public sealed record ScriptBackdoorResult(
    long OperationId,
    string TargetHostname,
    TimeSpan Duration);
