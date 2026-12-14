using NullByte.Domain;
using NullByte.Core.Narrative;
using NullByte.Domain.Players;
using System.Collections.Immutable;

namespace NullByte.Core.Persistence.Capture;

/// <summary>
/// Projects authoritative game state and its clock checkpoint into the durable save model.
/// This projection is independent of presentation views and query results.
/// </summary>
public static class GameSaveSnapshotFactory
{
    public static GameSaveSnapshot Create(
        GameState state,
        GameClockRestoreState clockState,
        ulong? randomState = null,
        NarrativeDeliveryQueueSnapshot? narrativeDeliveries = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(clockState);

        var orderedServers = state.Network.Servers
            .OrderBy(server => server.Id.ToString(), StringComparer.Ordinal)
            .ToArray();

        var servers = orderedServers
            .Select(server => new GameSaveServerSnapshot(
                server.Id.Value,
                server.Hostname,
                server.Money,
                server.MaximumMoney,
                server.MinimumSecurity,
                server.Security,
                server.RamGb,
                server.HasRootAccess)
            {
                BaseDifficulty = server.BaseDifficulty,
                RequiredHackingLevel = server.RequiredHackingLevel,
                GrowthParameter = server.GrowthParameter,
                HasBackdoor = server.HasBackdoor,
                SupportedPorts = server.SupportedPorts.Select(port => port.ToString()).Order().ToImmutableArray(),
                OpenedPorts = server.OpenedPorts.Select(port => port.ToString()).Order().ToImmutableArray(),
                RequiredPorts = server.RequiredPorts,
                IsCloudServer = server.IsCloudServer
            })
            .ToImmutableArray();

        var connections = orderedServers
            .SelectMany(server => state.Network.GetConnectedServers(server.Id)
                .Where(connected => StringComparer.Ordinal.Compare(
                    server.Id.ToString(),
                    connected.Id.ToString()) < 0)
                .OrderBy(connected => connected.Id.ToString(), StringComparer.Ordinal)
                .Select(connected => new GameSaveConnectionSnapshot(
                    server.Id.Value,
                    connected.Id.Value)))
            .ToImmutableArray();

        var files = ImmutableArray.CreateBuilder<GameSaveFileSnapshot>();
        var directories = ImmutableArray.CreateBuilder<GameSaveDirectorySnapshot>();

        foreach (var server in orderedServers)
        {
            foreach (var path in state.FileSystem.ListDirectories(server.Id))
                directories.Add(new GameSaveDirectorySnapshot(server.Id.Value, path));

            foreach (var path in state.FileSystem.ListFiles(server.Id))
            {
                if (!state.FileSystem.TryReadFile(server.Id, path, out var content) || content is null ||
                    !state.FileSystem.TryGetFileTimes(server.Id, path, out var times))
                {
                    throw new InvalidOperationException(
                        $"The virtual file system returned an inconsistent entry for '{path}' on '{server.Hostname}'.");
                }

                files.Add(new GameSaveFileSnapshot(
                    server.Id.Value,
                    path,
                    content,
                    times.Created,
                    times.Modified));
            }
        }

        var skillExperience = Enum.GetValues<SkillKind>()
            .ToImmutableDictionary(
                kind => kind.ToString(),
                kind => state.Player.Skills.GetExperience(kind),
                StringComparer.Ordinal);

        return new GameSaveSnapshot(
            state.CreatedAt,
            state.Player.Money,
            clockState.SimulationTime,
            clockState.AccumulatedTime,
            clockState.SimulationTick,
            clockState.SpeedMultiplier,
            servers,
            connections,
            string.Empty,
            string.Empty,
            randomState)
        {
            HomeServerId = state.Player.HomeServerId?.Value,
            PurchasedProgramIds = state.Player.OwnedProgramIds.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            CurrentServerId = state.Player.CurrentServerId?.Value,
            DiscoveredServerIds = state.Player.DiscoveredServerIds
                .Select(serverId => serverId.Value)
                .Order()
                .ToImmutableArray(),
            PlayerSkillExperience = skillExperience,
            Files = files.ToImmutable(),
            Directories = directories.ToImmutable(),
            PlayerWorkingDirectory = state.Player.CurrentDirectory,
            BotnetTotalEarned = state.Botnet.TotalEarned,
            BotnetNodes = state.Botnet.Nodes
                .Select(node => new GameSaveBotnetNodeSnapshot(node.Level, node.Ram, node.Cores))
                .ToImmutableArray(),
            Activity = state.Activities.Current is { } activity ? new GameSaveActivitySnapshot(activity.Kind.ToString(), activity.DefinitionId, activity.FacilityId, activity.CompanyId, activity.CareerId, activity.RankIndex, activity.Repeat, activity.Mode.ToString(), activity.DurationSeconds, activity.Elapsed.Ticks, activity.CycleSeconds, activity.MoneyEarned, activity.ExperienceEarned, activity.Attempts, activity.Successes, activity.FactionWorkKind?.ToString(), activity.FactionFavorAtStart) : null,
            CompanyReputation = state.Employment.Reputation.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            Employment = state.Employment.Jobs.ToImmutableDictionary(x => x.Key, x => new GameSaveEmploymentSnapshot(x.Value.Career, x.Value.Rank), StringComparer.OrdinalIgnoreCase),
            FactionInvited = state.Factions.Invited.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            FactionJoined = state.Factions.Joined.Order(StringComparer.OrdinalIgnoreCase).ToImmutableArray(),
            FactionReputation = state.Factions.Reputation.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            FactionFavor = state.Factions.Favor.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            InstalledAugmentations = state.Augmentations.Installed.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            QueuedAugmentations = state.Augmentations.Queued.ToImmutableArray(),
            AugmentationInstallCount = state.Augmentations.InstallCount,
            ProgressionMode = state.Progression.Mode.ToString(),
            ProgressionRunId = state.Progression.RunId,
            CompletedMilestoneIds = state.Progression.CompletedMilestoneIds.ToImmutableArray(),
            HasResolvedHackAttempt = state.Progression.HasResolvedHackAttempt,
            PendingNarrativeDeliveries = narrativeDeliveries?.Pending ?? [],
            AcknowledgedNarrativeDeliveryIds = narrativeDeliveries?.AcknowledgedIds ?? [],
            CompletedDialogueEntryIds = state.DialogueHistory.CompletedEntryIds,
            CommittedDialogueChoices = state.DialogueHistory.CommittedChoices
                .Select(choice => new GameSaveDialogueChoiceSetSnapshot(choice.EntryId, choice.ReplyIds))
                .ToImmutableArray(),
            PendingDialogueSceneIds = state.DialogueHistory.PendingSceneIds
        };
    }
}
