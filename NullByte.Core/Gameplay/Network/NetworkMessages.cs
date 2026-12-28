using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

public sealed record ScanCommand : ICommand<ScanResult>;

public sealed record ScanResult(
    string CurrentServer,
    ImmutableArray<string> Neighbors,
    ImmutableArray<string> NewlyDiscovered);

public sealed record ConnectCommand(string Hostname) : ICommand<string>;

public sealed record HomeCommand : ICommand<string>;

public sealed record NukeCommand(string? Hostname = null) : ICommand<NukeResult>;

public sealed record NukeResult(string Hostname);

public sealed record OpenServerPortCommand(ServerPort Port, string? Hostname = null) : ICommand<OpenServerPortResult>;

public sealed record OpenServerPortResult(
    string Hostname,
    ServerPort Port,
    int OpenedPorts,
    int RequiredPorts);

public sealed record GetNetworkOverviewQuery : IQuery<NetworkOverviewQueryResult>;

public sealed record GetServerDetailsQuery(string Hostname) : IQuery<ServerDetailsQueryResult?>;

public sealed record GetServerDetailsByIdQuery(ServerId ServerId) : IQuery<ServerDetailsQueryResult?>;

public sealed record ServersDiscovered(ImmutableArray<string> Servers) : GameEvent;

public sealed record ServerConnected(string Hostname, string PreviousHostname) : GameEvent;

public sealed record ServerPortOpened(
    string Hostname,
    ServerPort Port,
    int OpenedPorts,
    int RequiredPorts) : GameEvent;

public sealed record RootAccessGranted(string Hostname) : GameEvent;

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
