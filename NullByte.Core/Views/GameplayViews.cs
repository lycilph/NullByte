using NullByte.Core.Gameplay.Network;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record PlayerProfileView(
    decimal Money,
    string HomeServer,
    string CurrentServer,
    string CurrentDirectory,
    int HackingLevel,
    double HackingExperience,
    ImmutableArray<string> DiscoveredServers,
    ImmutableArray<SkillView> Skills = default);

public sealed record NetworkOverviewView(
    int DiscoveredServerCount,
    ImmutableArray<NetworkServerSummaryView> Servers);

public sealed record NetworkServerSummaryView(
    string Hostname,
    ImmutableArray<string> ConnectedDiscoveredServers,
    bool IsCurrent,
    bool HasRootAccess = false,
    bool HasBackdoor = false);

public sealed record ServerDetailsView(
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

public sealed record DirectoryEntryView(string Name, bool IsDirectory);

public sealed record DirectoryListingView(
    string Hostname,
    string Directory,
    ImmutableArray<DirectoryEntryView> Entries);

public sealed record FileContentView(
    string Hostname,
    string Path,
    string Content);
