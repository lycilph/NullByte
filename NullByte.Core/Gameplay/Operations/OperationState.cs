using System.Diagnostics;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay.Operations;

internal enum OperationType
{
    Hack,
    Grow,
    Weaken,
    Backdoor,
    Analyze,
    Sleep
}

[DebuggerDisplay("#{Id} {Type}, target = {TargetServerId}, threads = {Threads}, progress = {Progress}")]
internal sealed class OperationState
{
    public const string GameTimeTarget = "game time";

    public OperationState(long id, Actor owner, OperationType type, ServerId? targetServerId, int threads, TimeSpan duration)
    {
        Id = id;
        Owner = owner;
        Type = type;
        TargetServerId = targetServerId;
        Threads = threads;
        Duration = duration;
    }

    public long Id { get; }

    public Actor Owner { get; }

    public OperationType Type { get; }

    public ServerId? TargetServerId { get; }

    public int Threads { get; }

    public TimeSpan Duration { get; }

    public TimeSpan Elapsed { get; private set; }

    public string GetTargetHostname(NetworkState network) =>
        TargetServerId is { } serverId ? network.Get(serverId).Hostname : GameTimeTarget;

    public double Progress => Duration.Ticks <= 0
        ? 1d
        : Math.Clamp((double)Elapsed.Ticks / Duration.Ticks, 0d, 1d);

    public bool Advance(TimeSpan step)
    {
        if (step <= TimeSpan.Zero)
            return false;
        if (Elapsed >= Duration)
            return true;

        var remaining = Duration - Elapsed;
        Elapsed += step >= remaining ? remaining : step;
        return Elapsed >= Duration;
    }
}
