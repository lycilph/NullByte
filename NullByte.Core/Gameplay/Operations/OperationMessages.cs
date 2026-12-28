using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Operations;

public interface IOperationStart
{
    long OperationId { get; }
}

public interface IOperationEvent
{
    long OperationId { get; }
}

public sealed record HackCommand(int Threads = 1, string? Hostname = null) : ICommand<HackResult>;

public sealed record HackResult(long OperationId, string TargetHostname, TimeSpan Duration) : IOperationStart;

public sealed record GrowCommand(int Threads = 1, string? Hostname = null) : ICommand<GrowResult>;

public sealed record GrowResult(long OperationId, string TargetHostname, TimeSpan Duration) : IOperationStart;

public sealed record WeakenCommand(int Threads = 1, string? Hostname = null) : ICommand<WeakenResult>;

public sealed record WeakenResult(long OperationId, string TargetHostname, TimeSpan Duration) : IOperationStart;

public sealed record BackdoorCommand(string? Hostname = null) : ICommand<BackdoorResult>;

public sealed record BackdoorResult(long OperationId, string TargetHostname, TimeSpan Duration) : IOperationStart;

public sealed record SleepCommand(TimeSpan Duration) : ICommand<SleepResult>;

public sealed record SleepResult(long OperationId, TimeSpan Duration) : IOperationStart;

public sealed record CancelOperationCommand(long OperationId) : ICommand<bool>;

public sealed record CancelOwnedOperationsCommand : ICommand<int>;

public sealed record SetSimulationSpeedCommand(double Speed) : ICommand<double>;

public sealed record SetPausedCommand(bool Paused) : ICommand<bool>;

public sealed record HackCompleted(
    long OperationId,
    string TargetHostname,
    bool Succeeded,
    decimal MoneyStolen,
    double SecurityAfter,
    double ExperienceGained) : GameEvent, IOperationEvent;

public sealed record GrowCompleted(
    long OperationId,
    string TargetHostname,
    decimal MoneyGrown,
    double SecurityAfter,
    double ExperienceGained) : GameEvent, IOperationEvent;

public sealed record WeakenCompleted(
    long OperationId,
    string TargetHostname,
    double SecurityReduced,
    double SecurityAfter,
    double ExperienceGained) : GameEvent, IOperationEvent;

public sealed record BackdoorCompleted(long OperationId, string TargetHostname) : GameEvent, IOperationEvent;

public sealed record SleepCompleted(long OperationId) : GameEvent, IOperationEvent;

public sealed record SkillLevelGained(string Skill, int PreviousLevel, int NewLevel) : GameEvent;

public sealed record OperationCanceled(
    long OperationId,
    string Type,
    string TargetHostname,
    Actor Owner) : GameEvent, IOperationEvent;
