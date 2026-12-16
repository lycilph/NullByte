using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Botnets;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using System.Collections.Immutable;
using NullByte.Domain.Narrative;

namespace NullByte.Core.Persistence.Restoration;

/// <summary>Reconstructs fresh domain state from a validated, version-independent save snapshot.</summary>
public sealed class GameSaveRestorer
{
    private readonly Dictionary<(string ContentId, string FromVersion), IGameSaveMigration> migrations;
    private readonly IActivityCatalogProvider activityCatalogProvider;
    private readonly IInitialNetworkProvider? networkProvider;
    private readonly INarrativeCatalogProvider? narrativeCatalogProvider;
    private readonly IProgramCatalogProvider? programCatalogProvider;
    private readonly IProgressionCatalogProvider? progressionCatalogProvider;

    /// <param name="migrations">
    /// Upgrades for saves written against older content versions. At most one migration may start
    /// from a given content version.
    /// </param>
    public GameSaveRestorer(IActivityCatalogProvider activityCatalogProvider)
        : this([], activityCatalogProvider, null, null)
    {
    }

    public GameSaveRestorer(
        IEnumerable<IGameSaveMigration> migrations,
        IActivityCatalogProvider activityCatalogProvider,
        IInitialNetworkProvider? networkProvider = null,
        INarrativeCatalogProvider? narrativeCatalogProvider = null,
        IProgramCatalogProvider? programCatalogProvider = null,
        IProgressionCatalogProvider? progressionCatalogProvider = null)
    {
        ArgumentNullException.ThrowIfNull(migrations);
        ArgumentNullException.ThrowIfNull(activityCatalogProvider);

        this.migrations = [];
        this.activityCatalogProvider = activityCatalogProvider;
        this.networkProvider = networkProvider;
        this.narrativeCatalogProvider = narrativeCatalogProvider;
        this.programCatalogProvider = programCatalogProvider;
        this.progressionCatalogProvider = progressionCatalogProvider;
        foreach (var migration in migrations)
        {
            ArgumentNullException.ThrowIfNull(migration);
            ArgumentException.ThrowIfNullOrWhiteSpace(migration.ContentId);
            ArgumentException.ThrowIfNullOrWhiteSpace(migration.FromVersion);
            ArgumentException.ThrowIfNullOrWhiteSpace(migration.ToVersion);

            if (!this.migrations.TryAdd((migration.ContentId, migration.FromVersion), migration))
            {
                throw new ArgumentException(
                    $"More than one migration starts from content '{migration.ContentId}' version '{migration.FromVersion}'.",
                    nameof(migrations));
            }
        }
    }

    public RestoredGameState Restore(
        GameSaveSnapshot snapshot,
        string expectedContentId,
        string expectedContentVersion)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedContentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(expectedContentVersion);

        snapshot = MigrateToExpectedContent(snapshot, expectedContentId, expectedContentVersion);
        ValidateContentIdentity(snapshot, expectedContentId, expectedContentVersion);

        try
        {
            var activityCatalog = GameFactory.MapActivityCatalog(activityCatalogProvider.Load());
            var programCatalog = programCatalogProvider?.Load();
            var progressionCatalog = progressionCatalogProvider?.Load();
            ValidateCollections(snapshot, activityCatalog, programCatalog, progressionCatalog);
            var narrativeCatalog = narrativeCatalogProvider?.Load();
            ValidateNarrativeDeliveries(snapshot, narrativeCatalog);
            var dialogueHistory = CreateDialogueHistory(snapshot, narrativeCatalog);
            var network = new Network();
            var authoredServers = networkProvider?.Load().Servers.ToDictionary(server => server.Hostname, StringComparer.OrdinalIgnoreCase);
            foreach (var serverSnapshot in snapshot.Servers)
            {
                var supportedPorts = serverSnapshot.SupportedPorts.Select(port => Enum.Parse<ServerPort>(port, ignoreCase: true)).ToArray();
                var requiredPorts = serverSnapshot.RequiredPorts;
                if (supportedPorts.Length == 0 && requiredPorts == 0 && authoredServers is not null &&
                    authoredServers.TryGetValue(serverSnapshot.Hostname, out var authoredServer))
                {
                    supportedPorts = authoredServer.Ports.Select(port => Enum.Parse<ServerPort>(port, ignoreCase: true)).ToArray();
                    requiredPorts = authoredServer.RequiredPorts;
                }

                network.AddServer(new Server(
                    new ServerId(serverSnapshot.Id),
                    serverSnapshot.Hostname,
                    serverSnapshot.Money,
                    serverSnapshot.MaximumMoney,
                    serverSnapshot.MinimumSecurity,
                    serverSnapshot.Security,
                    serverSnapshot.RamGb,
                    serverSnapshot.HasRootAccess,
                    serverSnapshot.BaseDifficulty,
                    serverSnapshot.RequiredHackingLevel,
                    serverSnapshot.GrowthParameter,
                    serverSnapshot.HasBackdoor,
                    supportedPorts,
                    requiredPorts,
                    serverSnapshot.OpenedPorts.Select(port => Enum.Parse<ServerPort>(port, ignoreCase: true)),
                    serverSnapshot.IsCloudServer));
            }

            foreach (var connection in snapshot.Connections)
                network.Connect(new ServerId(connection.First), new ServerId(connection.Second));

            var fileSystem = new VirtualFileSystem();
            foreach (var directory in snapshot.Directories)
            {
                if (!network.Contains(new ServerId(directory.ServerId)))
                    throw new GameSaveRestoreException("The save references a directory on a server that does not exist.");
                fileSystem.RestoreDirectory(new ServerId(directory.ServerId), directory.Path);
            }
            foreach (var file in snapshot.Files)
            {
                if (!network.Contains(new ServerId(file.ServerId)))
                    throw new GameSaveRestoreException("The save references a file on a server that does not exist.");
                fileSystem.RestoreFile(new ServerId(file.ServerId), file.Path, file.Content, file.Created, file.Modified);
            }

            Player player;
            if (snapshot.HomeServerId is { } homeServerId)
            {
                if (!network.Contains(new ServerId(homeServerId)))
                    throw new GameSaveRestoreException("The saved home server does not exist in the saved network.");
                player = new Player(snapshot.PlayerMoney, new ServerId(homeServerId));
                foreach (var discoveredId in snapshot.DiscoveredServerIds)
                {
                    if (!network.Contains(new ServerId(discoveredId)))
                        throw new GameSaveRestoreException("The save references a discovered server that does not exist.");
                    player.DiscoverServer(new ServerId(discoveredId));
                }
                var currentServerId = snapshot.CurrentServerId ?? homeServerId;
                if (!network.Contains(new ServerId(currentServerId)))
                    throw new GameSaveRestoreException("The saved current server does not exist in the saved network.");
                if (!player.HasDiscoveredServer(new ServerId(currentServerId)))
                    throw new GameSaveRestoreException("The saved current server has not been discovered.");
                player.ConnectToServer(new ServerId(currentServerId));
            }
            else
            {
                if (snapshot.CurrentServerId is not null)
                    throw new GameSaveRestoreException("The save has a current server without a configured home server.");
                player = new Player(snapshot.PlayerMoney);
                foreach (var discoveredId in snapshot.DiscoveredServerIds)
                {
                    if (!network.Contains(new ServerId(discoveredId)))
                        throw new GameSaveRestoreException("The save references a discovered server that does not exist.");
                    player.DiscoverServer(new ServerId(discoveredId));
                }
            }

            foreach (var (name, experience) in snapshot.PlayerSkillExperience)
            {
                if (!Enum.TryParse<SkillKind>(name, ignoreCase: false, out var kind) || !Enum.IsDefined(kind))
                    throw new GameSaveRestoreException($"The save contains unknown player skill '{name}'.");
                player.Skills.RestoreExperience(kind, experience);
            }

            var botnet = new Botnet();
            botnet.Restore(snapshot.BotnetNodes.Select(node => new BotnetNode(node.Level, node.Ram, node.Cores)), snapshot.BotnetTotalEarned);
            var employment = new EmploymentState();
            employment.Restore(snapshot.CompanyReputation, snapshot.Employment.Select(x => new KeyValuePair<string, (string Career, int Rank)>(x.Key, (x.Value.Career, x.Value.Rank))));
            var activityState = new ActivityState();
            if (snapshot.Activity is { } savedActivity)
            {
                var kind = Enum.Parse<ActivityKind>(savedActivity.Kind, ignoreCase: false);
                var active = new Activity(kind, savedActivity.DefinitionId, ActivityMode.Background, savedActivity.DurationSeconds, savedActivity.Repeat, savedActivity.FacilityId, savedActivity.CompanyId, savedActivity.CareerId, savedActivity.RankIndex, savedActivity.FactionWorkKind is null ? null : Enum.Parse<FactionWorkKind>(savedActivity.FactionWorkKind, ignoreCase: false), savedActivity.FactionFavorAtStart);
                active.Restore(TimeSpan.FromTicks(savedActivity.ElapsedTicks), savedActivity.CycleSeconds, savedActivity.MoneyEarned, savedActivity.ExperienceEarned, savedActivity.Attempts, savedActivity.Successes);
                activityState.Restore(active);
            }
            player.RestorePrograms(snapshot.PurchasedProgramIds);
            var factions = new FactionState();
            factions.Restore(snapshot.FactionInvited, snapshot.FactionJoined, snapshot.FactionReputation, snapshot.FactionFavor);
            var augmentations = new AugmentationState();
            augmentations.RestoreInstalled(snapshot.InstalledAugmentations, snapshot.AugmentationInstallCount);
            augmentations.RestoreQueued(snapshot.QueuedAugmentations);
            if (!Enum.TryParse<ProgressionMode>(snapshot.ProgressionMode, ignoreCase: false, out var progressionMode) ||
                !Enum.IsDefined(progressionMode))
            {
                throw new GameSaveRestoreException(
                    $"The save contains an unknown progression mode '{snapshot.ProgressionMode}'.");
            }

            var progression = new GameProgressionState(
                progressionMode,
                snapshot.ProgressionRunId,
                snapshot.CompletedMilestoneIds,
                snapshot.HasResolvedHackAttempt);
            var state = new GameState(
                player, network, snapshot.GameCreatedAt, fileSystem, botnet, activityState,
                employment, factions, augmentations, progression, dialogueHistory);
            if (player.CurrentServerId is not null)
            {
                var workingDirectory = VirtualPath.NormalizeDirectory(snapshot.PlayerWorkingDirectory);
                if (!new WorkingDirectory(state).TryChange(workingDirectory, out _))
                    throw new GameSaveRestoreException("The saved working directory does not exist.");
            }
            else if (!string.IsNullOrEmpty(snapshot.PlayerWorkingDirectory))
            {
                throw new GameSaveRestoreException("The save has a working directory without a connected server.");
            }

            var clock = new GameClockRestoreState(
                snapshot.SimulationTime, snapshot.AccumulatedTime, snapshot.SimulationTick, snapshot.SpeedMultiplier);
            var deliveryQueue = new NarrativeDeliveryQueue(
                progression.RunId,
                new NarrativeDeliveryQueueSnapshot(
                    snapshot.PendingNarrativeDeliveries,
                    snapshot.AcknowledgedNarrativeDeliveryIds));
            return new RestoredGameState(state, clock, snapshot.RandomState, deliveryQueue.Capture());
        }
        catch (GameSaveRestoreException) { throw; }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or OverflowException)
        {
            throw new GameSaveRestoreException("The save contains game state that cannot be reconstructed.", exception);
        }
    }

    /// <summary>
    /// Applies the registered migrations, one version at a time, until the snapshot targets the
    /// expected content. A snapshot that cannot be brought there is returned unchanged so that
    /// the identity check reports the mismatch.
    /// </summary>
    private GameSaveSnapshot MigrateToExpectedContent(
        GameSaveSnapshot snapshot,
        string expectedContentId,
        string expectedContentVersion)
    {
        if (migrations.Count == 0 ||
            !string.Equals(snapshot.ContentId, expectedContentId, StringComparison.Ordinal))
        {
            return snapshot;
        }

        var current = snapshot;
        var visited = new HashSet<string>(StringComparer.Ordinal) { current.ContentVersion };

        while (!string.Equals(current.ContentVersion, expectedContentVersion, StringComparison.Ordinal))
        {
            if (!migrations.TryGetValue((current.ContentId, current.ContentVersion), out var migration))
                return snapshot;

            // A chain that revisits a version would never reach the expected content.
            if (!visited.Add(migration.ToVersion))
            {
                throw new GameSaveRestoreException(
                    $"The save migrations for content '{current.ContentId}' contain a cycle at version '{migration.ToVersion}'.");
            }

            GameSaveSnapshot migrated;
            try
            {
                migrated = migration.Migrate(current)
                    ?? throw new InvalidOperationException("A save migration returned no snapshot.");
            }
            catch (Exception exception) when (exception is not GameSaveRestoreException)
            {
                throw new GameSaveRestoreException(
                    $"The save could not be migrated from content version '{migration.FromVersion}' to '{migration.ToVersion}'.",
                    exception);
            }

            current = migrated with
            {
                ContentId = migration.ContentId,
                ContentVersion = migration.ToVersion
            };
        }

        return current;
    }

    private static void ValidateContentIdentity(
        GameSaveSnapshot snapshot,
        string expectedContentId,
        string expectedContentVersion)
    {
        if (!string.Equals(snapshot.ContentId, expectedContentId, StringComparison.Ordinal) ||
            !string.Equals(snapshot.ContentVersion, expectedContentVersion, StringComparison.Ordinal))
            throw new GameSaveRestoreException(
                $"The save targets content '{snapshot.ContentId}' version '{snapshot.ContentVersion}', " +
                $"but the active content is '{expectedContentId}' version '{expectedContentVersion}'.");
    }

    private static DialogueHistoryState CreateDialogueHistory(
        GameSaveSnapshot snapshot,
        NarrativeCatalog? narrativeCatalog)
    {
        DialogueHistoryState history;
        try
        {
            history = new DialogueHistoryState(
                snapshot.CompletedDialogueEntryIds,
                snapshot.CommittedDialogueChoices.Select(choice =>
                    new DialogueChoiceSet(choice.EntryId, choice.ReplyIds)),
                snapshot.PendingDialogueSceneIds);
        }
        catch (ArgumentException exception)
        {
            throw new GameSaveRestoreException("The save contains invalid dialogue history.", exception);
        }

        if (narrativeCatalog is null)
            return history;

        var entries = narrativeCatalog.DialogueEntries.ToDictionary(entry => entry.Id, StringComparer.Ordinal);
        foreach (var entryId in history.CompletedEntryIds)
        {
            if (!entries.ContainsKey(entryId))
                throw new GameSaveRestoreException($"The save references unknown completed dialogue entry '{entryId}'.");
        }

        foreach (var sceneId in history.PendingSceneIds)
        {
            if (!entries.TryGetValue(sceneId, out var entry) || entry.Kind != DialogueEntryKind.Scene)
                throw new GameSaveRestoreException($"The save references unknown pending dialogue Scene '{sceneId}'.");
        }

        foreach (var choiceSet in history.CommittedChoices)
        {
            if (!entries.TryGetValue(choiceSet.EntryId, out var entry))
                throw new GameSaveRestoreException($"The save contains choices for unknown dialogue entry '{choiceSet.EntryId}'.");
            ValidateCommittedDialoguePath(entry, choiceSet.ReplyIds);
        }

        return history;
    }

    private static void ValidateNarrativeDeliveries(GameSaveSnapshot snapshot, NarrativeCatalog? narrativeCatalog)
    {
        if (narrativeCatalog is null)
            return;

        var events = narrativeCatalog.Events.ToDictionary(item => item.Id, StringComparer.Ordinal);
        var discoveries = narrativeCatalog.Discoveries.ToDictionary(item => item.Id, StringComparer.Ordinal);
        foreach (var delivery in snapshot.PendingNarrativeDeliveries)
        {
            if (string.Equals(delivery.Category, "discovery", StringComparison.Ordinal))
            {
                if (delivery.Scope != NarrativeDeliveryScope.Permanent || !discoveries.ContainsKey(delivery.ContentId))
                    throw new GameSaveRestoreException($"The save references unknown narrative discovery '{delivery.ContentId}'.");
                continue;
            }

            if (!events.TryGetValue(delivery.ContentId, out var definition) ||
                definition.DeliveryScope != delivery.Scope ||
                !string.Equals(definition.Act, delivery.Act, StringComparison.Ordinal) ||
                !string.Equals(definition.Category, delivery.Category, StringComparison.Ordinal))
            {
                throw new GameSaveRestoreException($"The save references unknown or incompatible narrative event '{delivery.ContentId}'.");
            }
        }
    }

    private static void ValidateCommittedDialoguePath(DialogueEntry entry, ImmutableArray<string> replyIds)
    {
        var nodes = entry.Nodes.ToDictionary(node => node.Id, StringComparer.Ordinal);
        if (!nodes.TryGetValue(entry.RootNodeId, out var current))
            throw new GameSaveRestoreException($"Dialogue entry '{entry.Id}' has no valid root node.");

        for (var index = 0; index < replyIds.Length; index++)
        {
            var reply = current.Replies.FirstOrDefault(candidate => candidate.Id == replyIds[index]);
            if (reply is null)
                throw new GameSaveRestoreException($"The save contains an invalid committed reply path for dialogue entry '{entry.Id}'.");
            if (reply.NextNodeId is null)
            {
                if (index != replyIds.Length - 1)
                    throw new GameSaveRestoreException($"The save contains replies after a terminal choice for dialogue entry '{entry.Id}'.");
                return;
            }

            if (!nodes.TryGetValue(reply.NextNodeId, out current!))
                throw new GameSaveRestoreException($"Dialogue entry '{entry.Id}' references a missing node in a committed reply path.");
        }

        // A path may finish by reaching a leaf node rather than by selecting a reply
        // whose NextNodeId is null. Keep this rule aligned with DialogueRuntime.TryResolve.
        if (current.Replies.IsEmpty)
            return;

        throw new GameSaveRestoreException($"The saved reply path for dialogue entry '{entry.Id}' does not reach a terminal choice.");
    }

    private void ValidateCollections(
        GameSaveSnapshot snapshot,
        ActivityCatalog activityCatalog,
        ProgramCatalog? programCatalog,
        ProgressionCatalog? progressionCatalog)
    {
        if (snapshot.Servers.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid server collection.");
        if (snapshot.Connections.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid connection collection.");
        if (snapshot.Servers.Any(server => server is null)) throw new GameSaveRestoreException("The save contains a missing server entry.");
        if (snapshot.Connections.Any(connection => connection is null)) throw new GameSaveRestoreException("The save contains a missing connection entry.");
        if (snapshot.Files.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid file collection.");
        if (snapshot.Directories.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid directory collection.");
        if (snapshot.DiscoveredServerIds.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid discovered-server collection.");
        if (snapshot.BotnetNodes.IsDefault) throw new GameSaveRestoreException("The save does not contain a valid botnet node collection.");
        if (!double.IsFinite(snapshot.BotnetTotalEarned) || snapshot.BotnetTotalEarned < 0) throw new GameSaveRestoreException("The save contains invalid botnet lifetime earnings.");
        if (snapshot.BotnetNodes.Any(node => node is null || node.Level < 1 || node.Ram < 1 || !int.IsPow2(node.Ram) || node.Cores < 1))
            throw new GameSaveRestoreException("The save contains invalid botnet node data.");
        if (snapshot.PlayerSkillExperience is null) throw new GameSaveRestoreException("The save does not contain valid player skill data.");
        if (snapshot.CompanyReputation is null || snapshot.CompanyReputation.Any(x => string.IsNullOrWhiteSpace(x.Key) || !double.IsFinite(x.Value) || x.Value < 0)) throw new GameSaveRestoreException("The save contains invalid company reputation.");
        if (snapshot.Employment is null || snapshot.Employment.Any(x => string.IsNullOrWhiteSpace(x.Key) || string.IsNullOrWhiteSpace(x.Value.Career) || x.Value.Rank < 0)) throw new GameSaveRestoreException("The save contains invalid company employment.");
        if (snapshot.FactionInvited.IsDefault || snapshot.FactionJoined.IsDefault || snapshot.QueuedAugmentations.IsDefault ||
            snapshot.CompletedMilestoneIds.IsDefault || snapshot.PendingNarrativeDeliveries.IsDefault || snapshot.AcknowledgedNarrativeDeliveryIds.IsDefault || snapshot.CompletedDialogueEntryIds.IsDefault || snapshot.CommittedDialogueChoices.IsDefault || snapshot.PendingDialogueSceneIds.IsDefault ||
            snapshot.AcknowledgedNarrativeDeliveryIds.IsDefault || string.IsNullOrWhiteSpace(snapshot.ProgressionMode) ||
            snapshot.FactionReputation is null || snapshot.FactionFavor is null || snapshot.InstalledAugmentations is null ||
            snapshot.AugmentationInstallCount < 0)
            throw new GameSaveRestoreException("The save contains invalid progression state.");
        if (snapshot.FactionInvited.Any(string.IsNullOrWhiteSpace) || snapshot.FactionJoined.Any(string.IsNullOrWhiteSpace) ||
            snapshot.FactionInvited.Intersect(snapshot.FactionJoined, StringComparer.OrdinalIgnoreCase).Any() ||
            snapshot.FactionInvited.Distinct(StringComparer.OrdinalIgnoreCase).Count() != snapshot.FactionInvited.Length ||
            snapshot.FactionJoined.Distinct(StringComparer.OrdinalIgnoreCase).Count() != snapshot.FactionJoined.Length ||
            snapshot.QueuedAugmentations.Any(string.IsNullOrWhiteSpace) ||
            snapshot.CompletedMilestoneIds.Any(string.IsNullOrWhiteSpace) ||
            snapshot.PendingNarrativeDeliveries.Any(delivery => delivery is null) ||
            snapshot.AcknowledgedNarrativeDeliveryIds.Any(string.IsNullOrWhiteSpace) ||
            snapshot.CompletedMilestoneIds.Distinct(StringComparer.Ordinal).Count() != snapshot.CompletedMilestoneIds.Length ||
            (string.Equals(snapshot.ProgressionMode, "Freeplay", StringComparison.Ordinal) && snapshot.CompletedMilestoneIds.Length > 0) ||
            snapshot.ProgressionRunId == Guid.Empty ||
            snapshot.InstalledAugmentations.Any(x => string.IsNullOrWhiteSpace(x.Key) || x.Value < 1) ||
            snapshot.FactionReputation.Any(x => string.IsNullOrWhiteSpace(x.Key) || !double.IsFinite(x.Value) || x.Value < 0) ||
            snapshot.FactionFavor.Any(x => string.IsNullOrWhiteSpace(x.Key) || !double.IsFinite(x.Value) || x.Value < 0))
            throw new GameSaveRestoreException("The save contains invalid faction or augmentation data.");

        if (programCatalog is not null)
        {
            foreach (var programId in snapshot.PurchasedProgramIds)
            {
                if (programCatalog.Find(programId) is null)
                    throw new GameSaveRestoreException($"The save references unknown purchased program '{programId}'.");
            }

            foreach (var milestoneId in snapshot.CompletedMilestoneIds)
            {
                if (programCatalog.Progression.FindMilestone(milestoneId) is null)
                    throw new GameSaveRestoreException($"The save references unknown completed milestone '{milestoneId}'.");
            }
        }

        if (progressionCatalog is not null)
        {
            var factionIds = progressionCatalog.Factions.Select(faction => faction.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var augmentationIds = progressionCatalog.Augmentations.Select(augmentation => augmentation.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (snapshot.FactionInvited.Concat(snapshot.FactionJoined)
                    .Concat(snapshot.FactionReputation.Keys).Concat(snapshot.FactionFavor.Keys)
                    .Any(id => !factionIds.Contains(id)))
                throw new GameSaveRestoreException("The save references a faction that is not present in the active content.");
            if (snapshot.InstalledAugmentations.Keys.Concat(snapshot.QueuedAugmentations)
                    .Any(id => !augmentationIds.Contains(id)))
                throw new GameSaveRestoreException("The save references an augmentation that is not present in the active content.");
        }

        foreach (var (companyId, job) in snapshot.Employment)
        {
            var company = activityCatalog.Companies.FirstOrDefault(c => c.Id.Equals(companyId, StringComparison.OrdinalIgnoreCase));
            var career = company?.Careers.FirstOrDefault(c => c.Id.Equals(job.Career, StringComparison.OrdinalIgnoreCase));
            if (career is null || job.Rank >= career.Ranks.Length)
                throw new GameSaveRestoreException("The save contains an unknown company career rank.");
        }

        if (snapshot.Activity is { } active)
        {
            if (!Enum.TryParse<ActivityKind>(active.Kind, ignoreCase: false, out var kind) || !Enum.IsDefined(kind) ||
                !Enum.TryParse<ActivityMode>(active.Mode, ignoreCase: false, out var mode) || !Enum.IsDefined(mode))
                throw new GameSaveRestoreException("The save contains an unknown activity type or mode.");

            var validDefinition = kind switch
            {
                ActivityKind.Study or ActivityKind.Training => active.DurationSeconds == 0 && active.RankIndex == 0 &&
                    active.CompanyId is null && active.CareerId is null &&
                    activityCatalog.Courses.Any(course => course.Id.Equals(active.DefinitionId, StringComparison.OrdinalIgnoreCase) &&
                        course.Kind == kind && activityCatalog.Facilities.Any(facility =>
                            facility.Id.Equals(active.FacilityId, StringComparison.OrdinalIgnoreCase) && facility.Kind == kind &&
                            (course.AllowedFacilityIds.IsDefaultOrEmpty ||
                             course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase)))),
                ActivityKind.Work => active.DurationSeconds == 0 && active.FacilityId is null && active.CompanyId is not null &&
                    active.CompanyId.Equals(active.DefinitionId, StringComparison.OrdinalIgnoreCase) && active.CareerId is not null &&
                    activityCatalog.Companies.Any(company => company.Id.Equals(active.CompanyId, StringComparison.OrdinalIgnoreCase) &&
                        company.Careers.Any(career => career.Id.Equals(active.CareerId, StringComparison.OrdinalIgnoreCase) && active.RankIndex < career.Ranks.Length)),
                ActivityKind.FactionWork => active.RankIndex == 0 && active.DurationSeconds == 0 &&
                    active.FacilityId is null && active.CompanyId is null && active.CareerId is null &&
                    active.FactionWorkKind is not null &&
                    Enum.TryParse<FactionWorkKind>(active.FactionWorkKind, ignoreCase: false, out var factionWorkKind) &&
                    Enum.IsDefined(factionWorkKind) && double.IsFinite(active.FactionFavorAtStart) && active.FactionFavorAtStart >= 0,
                ActivityKind.Crime => active.RankIndex == 0 && active.FacilityId is null && active.CompanyId is null && active.CareerId is null &&
                    activityCatalog.Crimes.Any(crime => crime.Id.Equals(active.DefinitionId, StringComparison.OrdinalIgnoreCase) &&
                        crime.DurationSeconds == active.DurationSeconds && active.CycleSeconds < crime.DurationSeconds),
                _ => false
            };
            if (!validDefinition) throw new GameSaveRestoreException("The saved activity references an unavailable or invalid definition.");
        }
        if (snapshot.Activity is { } activityProgress && (!double.IsFinite(activityProgress.FactionFavorAtStart) || activityProgress.FactionFavorAtStart < 0 || activityProgress.ElapsedTicks < 0 || activityProgress.RankIndex < 0 || activityProgress.Attempts < 0 || activityProgress.Successes < 0 || activityProgress.Successes > activityProgress.Attempts || !double.IsFinite(activityProgress.DurationSeconds) || activityProgress.DurationSeconds < 0 || !double.IsFinite(activityProgress.CycleSeconds) || activityProgress.CycleSeconds < 0 || !double.IsFinite(activityProgress.MoneyEarned) || !double.IsFinite(activityProgress.ExperienceEarned) || activityProgress.ExperienceEarned < 0)) throw new GameSaveRestoreException("The save contains invalid activity progress.");
        if (snapshot.Files.Any(file => file is null)) throw new GameSaveRestoreException("The save contains a missing file entry.");
        if (snapshot.Directories.Any(directory => directory is null)) throw new GameSaveRestoreException("The save contains a missing directory entry.");
        var paths = new HashSet<(Guid ServerId, string Path)>();
        foreach (var directory in snapshot.Directories)
        {
            var path = VirtualPath.NormalizeDirectory(directory.Path);
            if (path.Length == 0 || !paths.Add((directory.ServerId, path)))
                throw new GameSaveRestoreException("The save contains a duplicate or root directory entry.");
        }
        foreach (var file in snapshot.Files)
        {
            var path = VirtualPath.NormalizeFile(file.Path);
            if (!paths.Add((file.ServerId, path)))
                throw new GameSaveRestoreException("The save contains a duplicate file-system path.");
        }
    }
}
