using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record PlayerProfileView(
    Guid? HomeServerId,
    Guid? CurrentServerId,
    string CurrentDirectory,
    ImmutableArray<Guid> DiscoveredServerIds);

/// <summary>
/// A discovered server in the network overview. <paramref name="CanConnect"/> is Core's authoritative answer to
/// "would a Connect command to this server be accepted right now" (not the current server, and either backdoored
/// or directly linked to the current server); presentation only explains the reason.
/// </summary>
public sealed record NetworkServerSummaryView(
    Guid Id,
    string Hostname,
    ImmutableArray<Guid> ConnectedDiscoveredServerIds,
    bool IsCurrent = false,
    bool HasRootAccess = false,
    bool HasBackdoor = false,
    int OpenedPortCount = 0,
    int RequiredPortCount = 0,
    bool CanConnect = false);

public sealed record NetworkOverviewView(
    int DiscoveredServerCount,
    ImmutableArray<NetworkServerSummaryView> DiscoveredServers);

public sealed record ServerDetailsView(
    Guid Id,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double Security,
    double MinimumSecurity,
    double RamGb,
    bool HasRootAccess,
    double BaseDifficulty,
    int RequiredHackingLevel,
    double GrowthParameter,
    bool HasBackdoor,
    ImmutableArray<Guid> ConnectedDiscoveredServerIds,
    ImmutableArray<string> SupportedPorts = default,
    ImmutableArray<string> OpenedPorts = default,
    int RequiredPorts = 0);

public sealed record DirectoryEntryView(string Name, bool IsDirectory);

public sealed record DirectoryListingView(
    Guid ServerId,
    string Directory,
    ImmutableArray<DirectoryEntryView> Entries);

public sealed record FileContentView(
    Guid ServerId,
    string Path,
    string Content,
    DateTimeOffset Created,
    DateTimeOffset Modified);

public sealed record BotnetConfigurationView(
    int MaximumLevel,
    int MaximumRam,
    int MaximumCores,
    string LevelUpgradeLabel,
    string RamUpgradeLabel,
    string CoresUpgradeLabel,
    string LevelUpgradeDescription,
    string RamUpgradeDescription,
    string CoresUpgradeDescription);
