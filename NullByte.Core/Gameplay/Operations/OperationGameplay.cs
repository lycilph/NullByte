using NullByte.Core.Contracts;

namespace NullByte.Core.Gameplay.Operations;

public sealed record HackCommand(int Threads = 1) : ICommand<HackResult>;

public sealed record HackResult(long OperationId, string TargetHostname, TimeSpan Duration);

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
    double ExperienceGained) : GameEvent;

public sealed record SkillLevelGained(string Skill, int PreviousLevel, int NewLevel) : GameEvent;

public sealed record OperationCanceled(
    long OperationId,
    string Type,
    string TargetHostname,
    Actor Owner) : GameEvent;
