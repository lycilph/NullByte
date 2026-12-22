using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

/// <summary>Starts a fixed-duration analysis of a discovered server; null targets the current server.</summary>
public sealed record AnalyzeCommand(string? Hostname = null) : ICommand<AnalyzeStartResult>;

public sealed record AnalyzeStartResult(long OperationId, string TargetHostname, TimeSpan Duration) : IOperationStart;

public sealed record AnalyzePortStatus(ServerPort Port, bool IsOpen);

public sealed record AnalyzeResult(
    string Hostname,
    bool HasRootAccess,
    bool HasBackdoor,
    int RequiredPorts,
    ImmutableArray<AnalyzePortStatus> Ports,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    int RequiredHackingLevel,
    double GrowthParameter,
    double BaseDifficulty,
    double RamGb);

public sealed record AnalyzeCompleted(long OperationId, AnalyzeResult Result) : GameEvent, IOperationEvent;
