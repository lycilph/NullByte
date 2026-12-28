using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

/// <summary>
/// Records the legacy script-started fact for ephemeral source runs that do not create a file-backed process.
/// </summary>
public sealed record RecordScriptStartedCommand(
    string Hostname,
    string Filename,
    int Threads = 1,
    double RamCost = 0d,
    int ProcessId = 0) : ICommand<bool>;

public sealed record StartScriptProcessCommand(
    string Hostname,
    string Filename,
    ImmutableArray<string> Args = default,
    int Threads = 1,
    double RamCost = 0d,
    ImmutableArray<int> AncestorPids = default,
    Guid StorageId = default,
    ImmutableDictionary<string, PersistedScriptValue>? Storage = null) : ICommand<int>;

public sealed record CompleteScriptProcessCommand(
    int Pid,
    ScriptProcessState Outcome = ScriptProcessState.Completed) : ICommand<ScriptProcessInfo>;

public sealed record KillScriptProcessCommand(int Pid) : ICommand<bool>;

public sealed record KillAllScriptProcessesCommand : ICommand<int>;

public sealed record SetScriptStorageCommand(
    int Pid,
    string Key,
    PersistedScriptValue Value) : ICommand<bool>;

public sealed record RemoveScriptStorageCommand(int Pid, string Key) : ICommand<bool>;

public sealed record ClearScriptStorageCommand(int Pid) : ICommand<bool>;

public sealed record QueuePendingScriptRestartsCommand(
    ImmutableArray<PersistedScriptProcess> Records) : ICommand<int>;

public sealed record ClaimPendingScriptRestartsCommand : ICommand<ImmutableArray<PersistedScriptProcess>>;

public sealed record GetScriptProcessesQuery(ServerId ServerId) : IQuery<ImmutableArray<ScriptProcessInfo>>;

public sealed record GetScriptProcessQuery(int Pid) : IQuery<ScriptProcessInfo?>;

public sealed record GetServerUsedRamQuery(ServerId ServerId) : IQuery<double>;

public sealed record GetScriptStorageQuery(
    int Pid,
    Actor Actor) : IQuery<ImmutableDictionary<string, PersistedScriptValue>?>;

public sealed record GetPendingScriptRestartsQuery : IQuery<ImmutableArray<PersistedScriptProcess>>;

public sealed record ScriptStarted(
    int ProcessId,
    string Hostname,
    string Filename,
    int Threads,
    double RamCost) : GameEvent;

public sealed record ScriptKillRequested(ImmutableArray<int> Pids) : GameEvent;
