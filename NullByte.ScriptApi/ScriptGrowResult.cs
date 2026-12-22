namespace NullByte.ScriptApi;

public sealed record ScriptGrowResult(
    long OperationId,
    string TargetHostname,
    TimeSpan Duration,
    decimal MoneyGrown,
    double SecurityAfter,
    double ExperienceGained);
