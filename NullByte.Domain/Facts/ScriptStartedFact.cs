namespace NullByte.Domain.Facts;

/// <summary>Describes a script process successfully starting on a server.</summary>
public sealed record ScriptStartedFact(
    int ProcessId,
    string Hostname,
    string Filename,
    int Threads,
    double RamCost) : IGameFact
{
    public string Id => GameFactIds.ScriptStarted;
}
