using NullByte.Core.Content;
using NullByte.Core.Gameplay;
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

    ServerId HomeServerId { get; }

    ServerId CurrentServerId { get; }

    string CurrentDirectory { get; }

    IReadOnlyCollection<ServerId> DiscoveredServers { get; }

    double GetExperience(string skillId);

    bool HasDiscovered(ServerId serverId);
}

internal interface IServerStateView
{
    ServerId Id { get; }

    string Hostname { get; }

    bool IsCloudServer { get; }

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
    IReadOnlyCollection<IServerStateView> Servers { get; }

    IServerStateView? Find(ServerId serverId);

    IServerStateView? Find(string hostname);

    IServerStateView Get(ServerId serverId);

    IServerStateView Get(string hostname);

    bool AreConnected(ServerId first, ServerId second);

    IEnumerable<IServerStateView> GetConnectedServers(ServerId serverId);
}

internal interface IFileSystemStateView
{
    bool FileExists(ServerId serverId, string path);

    bool DirectoryExists(ServerId serverId, string path);

    bool HasFileAncestor(ServerId serverId, string path);

    bool HasChildren(ServerId serverId, string directory);

    bool TryReadFile(ServerId serverId, string path, out string content);

    bool TryListDirectory(ServerId serverId, string directory, out IReadOnlyList<FileSystemEntry> entries);
}

internal interface ICompanyStateView
{
    bool IsEmployedAt(string companyId);

    string? GetEmployedCareerId(string companyId);

    string? GetEmployedRankId(string companyId);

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

    bool IsRuleCompleted(Lifetime lifetime, string ruleId);

    bool IsDialogueEntryCompleted(string entryId);

    bool IsDialogueScenePending(string entryId);

    ImmutableArray<string> GetCommittedReplyIds(string entryId);

    bool HasRecordedChoice(string entryId, string replyId);

    bool IsDiscoveryRecorded(string discoveryId);
}
