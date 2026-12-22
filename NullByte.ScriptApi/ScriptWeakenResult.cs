namespace NullByte.ScriptApi;

public sealed record ScriptWeakenResult(
    long OperationId,
    string TargetHostname,
    TimeSpan Duration,
    double SecurityReduced,
    double SecurityAfter,
    double ExperienceGained);
