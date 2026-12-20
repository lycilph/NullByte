namespace NullByte.ScriptApi;

public sealed record ScriptHackResult(
    long OperationId,
    string TargetHostname,
    TimeSpan Duration,
    bool Succeeded,
    decimal MoneyStolen,
    double SecurityAfter,
    double ExperienceGained);
