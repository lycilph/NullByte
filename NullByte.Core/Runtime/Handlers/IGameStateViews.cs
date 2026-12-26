using NullByte.Core.Content;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Programs;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal interface IPlayerStateView
{
    decimal Money { get; }

    double HackingExperience { get; }

    string HomeServer { get; }

    string CurrentServer { get; }

    string CurrentDirectory { get; }

    IReadOnlyCollection<string> DiscoveredServers { get; }

    double GetExperience(string skillId);

    bool HasDiscovered(string hostname);
}

internal interface IServerStateView
{
    string Hostname { get; }

    decimal Money { get; }

    decimal MaximumMoney { get; }

    double MinimumSecurity { get; }

    double Security { get; }

    double BaseDifficulty { get; }

    int RequiredHackingLevel { get; }

    double GrowthParameter { get; }

    double RamGb { get; }

    ImmutableArray<ServerPort> SupportedPorts { get; }

    int RequiredPorts { get; }

    ImmutableArray<ServerPort> OpenPorts { get; }

    bool HasRootAccess { get; }

    bool HasBackdoor { get; }

    bool HasPortOpen(ServerPort port);
}

internal interface INetworkStateView
{
    IServerStateView? Find(string hostname);

    IServerStateView Get(string hostname);

    bool AreConnected(string firstHostname, string secondHostname);

    IEnumerable<IServerStateView> GetConnectedServers(string hostname);
}

internal interface IFileSystemStateView
{
    bool FileExists(string hostname, string path);

    bool DirectoryExists(string hostname, string path);

    bool HasFileAncestor(string hostname, string path);

    bool HasChildren(string hostname, string directory);

    bool TryReadFile(string hostname, string path, out string content);

    bool TryListDirectory(string hostname, string directory, out IReadOnlyList<FileSystemEntry> entries);
}

internal interface ICompanyStateView
{
    string? EmployedRankId { get; }

    bool IsEmployedAt(string companyId);

    double GetReputation(string companyId);
}

internal interface IFactionStateView
{
    IReadOnlyCollection<string> Joined { get; }

    ImmutableDictionary<string, double> FavorSnapshot { get; }

    ImmutableDictionary<string, double> ReputationSnapshot { get; }

    bool IsInvited(string factionId);

    bool IsJoined(string factionId);

    bool IsBlockedByEnemy(FactionDefinition faction);

    double GetReputation(string factionId);

    double GetFavor(string factionId);
}

internal interface IAugmentationStateView
{
    int InstallCount { get; }

    ImmutableArray<string> Queued { get; }

    IReadOnlyDictionary<string, int> Installed { get; }

    int GetInstalledLevel(string augmentationId);

    bool IsInstalled(string augmentationId);

    int GetQueuedCount(string augmentationId);
}

internal interface IHardwareStateView
{
    ImmutableArray<string> EffectiveOwned { get; }

    bool IsOwned(string hardwareId);

    HardwareAvailability GetAvailability(HardwareDefinition definition, decimal money);
}

internal interface IProgramStateView
{
    bool IsOwned(string programId);

    ProgramAvailability GetAvailability(ProgramDefinition definition, decimal money);

    bool OwnsOpenerFor(GameContent content, ServerPort port);
}

internal interface IBotnetStateView
{
    IReadOnlyList<BotnetNodeState> Nodes { get; }

    decimal TotalEarned { get; }
}

internal interface IChronicleStateView
{
    ImmutableArray<string> EffectiveUnlocks { get; }

    ImmutableArray<string> EffectiveDiscoveries { get; }

    ImmutableArray<string> EffectiveCompletedDialogueEntries { get; }

    bool IsUnlocked(string unlockId);
}
