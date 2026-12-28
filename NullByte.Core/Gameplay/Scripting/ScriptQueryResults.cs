using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Scripting;

public enum ScriptProcessState
{
    Running,
    Completed,
    Failed,
    Killed
}

/// <summary>Immutable description of one active script process.</summary>
public sealed record ScriptProcessInfo(
    int Pid,
    string Filename,
    ImmutableArray<string> Args,
    int Threads,
    ServerId HostServerId,
    string Hostname,
    ScriptProcessState State,
    double RamCost,
    ImmutableArray<int> AncestorPids);

/// <summary>Stable actor identifiers for script processes.</summary>
public static class ScriptActors
{
    public const string ProcessActorPrefix = "process-";

    public static Actor ForProcess(int pid) =>
        Actor.Script(IdForProcess(pid));

    public static string IdForProcess(int pid) =>
        string.Concat(ProcessActorPrefix, pid.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static bool IsProcessActor(Actor actor, int pid) =>
        actor.Kind == ActorKind.Script &&
        string.Equals(actor.Id, IdForProcess(pid), StringComparison.Ordinal);
}
