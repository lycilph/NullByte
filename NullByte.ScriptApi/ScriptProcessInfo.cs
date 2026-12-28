namespace NullByte.ScriptApi;

/// <summary>Lifecycle state of a running script process as seen by scripts.</summary>
public enum ScriptProcessState
{
    Running,
    Completed,
    Failed,
    Killed,
}

/// <summary>Immutable description of one launched script process.</summary>
public sealed record ScriptProcessInfo(
    int Pid,
    string Filename,
    IReadOnlyList<string> Args,
    int Threads,
    string Hostname,
    ScriptProcessState State,
    double RamCost);
