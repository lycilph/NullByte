using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Network;

public sealed record NetworkOverviewQueryResult(
    int DiscoveredServerCount,
    ImmutableArray<NetworkServerSummaryQueryResult> Servers);

public sealed record NetworkServerSummaryQueryResult(
    ServerId ServerId,
    string Hostname,
    ImmutableArray<string> ConnectedDiscoveredServers,
    bool IsCurrent,
    bool HasRootAccess = false,
    bool HasBackdoor = false,
    int OpenedPortCount = 0,
    int RequiredPortCount = 0,
    bool CanConnect = false);

public sealed record ServerDetailsQueryResult(
    ServerId ServerId,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    double BaseDifficulty,
    int RequiredHackingLevel,
    double GrowthParameter,
    double RamGb,
    bool IsCurrent,
    ImmutableArray<string> ConnectedDiscoveredServers,
    ImmutableArray<ServerPort> SupportedPorts = default,
    ImmutableArray<ServerPort> OpenPorts = default,
    int RequiredPorts = 0,
    bool HasRootAccess = false,
    bool HasBackdoor = false);
