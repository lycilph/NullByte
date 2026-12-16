using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Narrative;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Persistence;

public sealed class GameSaveRestorerTests
{
    private static readonly Guid homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Restore_ValidSnapshot_ReconstructsDomainStateAndClock()
    {
        var createdAt = DateTimeOffset.Parse("2026-12-01T10:15:00+01:00");
        var snapshot = CreateSnapshot() with { GameCreatedAt = createdAt };

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(createdAt, restored.State.CreatedAt);
        Assert.Equal(1234.50m, restored.State.Player.Money);
        Assert.Equal(2, restored.State.Network.Servers.Count);
        var home = restored.State.Network.GetServer(new(homeId));
        var remote = restored.State.Network.GetServer(new(remoteId));
        Assert.Equal("home", home.Hostname);
        Assert.Equal(0m, home.Money);
        Assert.Equal(100m, remote.Money);
        Assert.True(home.HasRootAccess);
        Assert.False(remote.HasRootAccess);
        Assert.Equal(remoteId, Assert.Single(restored.State.Network.GetConnectedServers(new(homeId))).Id.Value);

        Assert.Equal(TimeSpan.FromMinutes(11), restored.Clock.SimulationTime);
        Assert.Equal(TimeSpan.FromMinutes(1), restored.Clock.AccumulatedTime);
        Assert.Equal(1440, restored.Clock.SimulationTick);
        Assert.Equal(2, restored.Clock.SpeedMultiplier);
        Assert.Equal("", restored.State.Player.CurrentDirectory);
        Assert.Empty(restored.State.FileSystem.ListFiles(new(homeId)));
        Assert.Equal(321.5, restored.State.Botnet.TotalEarned);
        var node = Assert.Single(restored.State.Botnet.Nodes);
        Assert.Equal(3, node.Level);
        Assert.Equal(8, node.Ram);
        Assert.Equal(2, node.Cores);
    }

    [Fact]
    public void Restore_UnknownCompletedMilestone_RejectsSaveAgainstProgressionCatalog()
    {
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            CompletedMilestoneIds = ["tutorial.missing"]
        };
        var programCatalog = new ProgramCatalog([], new GameplayProgressionCatalog(
            [],
            [],
            [new ProgressionMilestone("tutorial.scan", "Scan", "", "network.scan", [], [])]));
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            programCatalogProvider: new StubProgramCatalogProvider(programCatalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_UnknownPurchasedProgram_RejectsSaveAgainstProgramCatalog()
    {
        var snapshot = CreateSnapshot() with { PurchasedProgramIds = ["missing-program"] };
        var programCatalog = new ProgramCatalog(
            [new ProgramOffer("brutessh", "BruteSSH", "", 500m, [])],
            GameplayProgressionCatalog.Empty);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            programCatalogProvider: new StubProgramCatalogProvider(programCatalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_UnknownFaction_RejectsSaveAgainstProgressionCatalog()
    {
        var snapshot = CreateSnapshot() with { FactionJoined = ["missing-faction"] };
        var progressionCatalog = new ProgressionCatalog(
            [new FactionDefinition("ghostline", "Ghostline", "", new(1, [], 0m, ImmutableDictionary<string, int>.Empty, 0, ImmutableDictionary<string, double>.Empty), [], [])],
            []);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            progressionCatalogProvider: new StubProgressionCatalogProvider(progressionCatalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_UnknownAugmentation_RejectsSaveAgainstProgressionCatalog()
    {
        var snapshot = CreateSnapshot() with
        {
            InstalledAugmentations = ImmutableDictionary<string, int>.Empty.Add("missing-augmentation", 1)
        };
        var progressionCatalog = new ProgressionCatalog(
            [],
            [new AugmentationDefinition("neural-boost", "Neural Boost", "", [], 100m, 1, [], ImmutableDictionary<string, double>.Empty, false)]);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            progressionCatalogProvider: new StubProgressionCatalogProvider(progressionCatalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_UnknownPendingNarrativeEvent_RejectsSaveAgainstNarrativeCatalog()
    {
        var runId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = runId,
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery($"run:{runId:N}:event.missing", "event.missing", "act-1", "system", "Missing", NarrativeDeliveryScope.Run, 1)
            ]
        };
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(new NarrativeCatalog([], [], [])));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_ProgressionState_PreservesFactionStandingAndAugmentationQueue()
    {
        var snapshot = CreateSnapshot() with
        {
            FactionInvited = ["nightwatch"],
            FactionJoined = ["test-lab"],
            FactionReputation = ImmutableDictionary<string, double>.Empty.Add("test-lab", 125.5),
            FactionFavor = ImmutableDictionary<string, double>.Empty.Add("ghostline", 4),
            InstalledAugmentations = ImmutableDictionary<string, int>.Empty.Add("neural-boost", 2),
            QueuedAugmentations = ["test-augmentation", "test-augmentation"],
            AugmentationInstallCount = 3
        };

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Contains("nightwatch", restored.State.Factions.Invited);
        Assert.Contains("test-lab", restored.State.Factions.Joined);
        Assert.Equal(125.5, restored.State.Factions.GetReputation("test-lab"));
        Assert.Equal(4, restored.State.Factions.GetFavor("ghostline"));
        Assert.Equal(2, restored.State.Augmentations.GetInstalledLevel("neural-boost"));
        Assert.Equal(new[] { "test-augmentation", "test-augmentation" }, restored.State.Augmentations.Queued);
        Assert.Equal(3, restored.State.Augmentations.InstallCount);
    }

    [Fact]
    public void Restore_TutorialProgressionState_PreservesRunAndCompletedMilestones()
    {
        var runId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = runId,
            CompletedMilestoneIds = ["tutorial.scan", "tutorial.connect"],
            HasResolvedHackAttempt = false
        };

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance)
            .Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(ProgressionMode.Tutorial, restored.State.Progression.Mode);
        Assert.Equal(runId, restored.State.Progression.RunId);
        Assert.Equal(["tutorial.connect", "tutorial.scan"], restored.State.Progression.CompletedMilestoneIds);
        Assert.False(restored.State.Progression.HasResolvedHackAttempt);
    }

    [Fact]
    public void Restore_PendingNarrativeDeliveries_PreservesAcknowledgementsAndSequenceOrder()
    {
        var runId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = runId,
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery($"run:{runId:N}:event.second", "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Run, 2),
                new NarrativeDelivery("permanent:event.first", "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Permanent, 1)
            ],
            AcknowledgedNarrativeDeliveryIds = ["permanent:event.acknowledged"]
        };

        var narrativeCatalog = new NarrativeCatalog(
        [
            new NarrativeEvent("event.first", "act-1", "system", "fact.first", null, "First", NarrativeDeliveryScope.Permanent, [], null),
            new NarrativeEvent("event.second", "act-1", "system", "fact.second", null, "Second", NarrativeDeliveryScope.Run, [], null)
        ],
        [],
        []);
        var restored = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(narrativeCatalog))
            .Restore(snapshot, "nullbyte.default", "1.0.0");

        var deliveries = Assert.IsType<NarrativeDeliveryQueueSnapshot>(restored.NarrativeDeliveries);
        Assert.Equal(["First", "Second"], deliveries.Pending.Select(item => item.Message));
        Assert.Equal("permanent:event.acknowledged", Assert.Single(deliveries.AcknowledgedIds));
    }

    [Fact]
    public void Restore_DuplicatePendingNarrativeSequences_RejectsInvalidState()
    {
        var runId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = runId,
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery($"run:{runId:N}:event.first", "event.first", "act-1", "system", "First", NarrativeDeliveryScope.Run, 1),
                new NarrativeDelivery($"run:{runId:N}:event.second", "event.second", "act-1", "system", "Second", NarrativeDeliveryScope.Run, 1)
            ]
        };

        Assert.Throws<GameSaveRestoreException>(() =>
            new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_SnapshotWithoutHackAttemptState_TreatsGuaranteeAsConsumed()
    {
        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance)
            .Restore(CreateSnapshot(), "nullbyte.default", "1.0.0");

        Assert.True(restored.State.Progression.HasResolvedHackAttempt);
    }

    [Fact]
    public void Restore_FreeplayWithCompletedMilestones_RejectsInvalidState()
    {
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Freeplay",
            CompletedMilestoneIds = ["tutorial.scan"]
        };

        Assert.Throws<GameSaveRestoreException>(() =>
            new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_FileSystemAndWorkingDirectory_ReconstructsFilesDirectoriesAndTimes()
    {
        var created = DateTimeOffset.Parse("2026-12-01T10:15:00Z");
        var snapshot = CreateSnapshot() with
        {
            HomeServerId = homeId,
            CurrentServerId = homeId,
            DiscoveredServerIds = [homeId],
            Directories = [new(homeId, "tools"), new(remoteId, "empty")],
            Files = [new(homeId, "tools/a.txt", "data", created, created.AddMinutes(1))],
            PlayerWorkingDirectory = "tools"
        };

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal("tools", restored.State.Player.CurrentDirectory);
        Assert.True(restored.State.FileSystem.TryReadFile(new(homeId), "tools/a.txt", out var content));
        Assert.Equal("data", content);
        Assert.True(restored.State.FileSystem.TryGetFileTimes(new(homeId), "tools/a.txt", out var times));
        Assert.Equal(created, times.Created);
        Assert.Equal(created.AddMinutes(1), times.Modified);
        Assert.True(restored.State.FileSystem.DirectoryExists(new(remoteId), "empty"));
    }

    [Fact]
    public void Restore_MissingWorkingDirectory_RejectsInvalidState()
    {
        var snapshot = CreateSnapshot() with
        {
            HomeServerId = homeId,
            CurrentServerId = homeId,
            DiscoveredServerIds = [homeId],
            PlayerWorkingDirectory = "missing"
        };
        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_LegacyUnknownContentIdentity_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            ContentId = "legacy.unknown",
            ContentVersion = "unknown"
        };

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("targets content", exception.Message);
    }

    [Fact]
    public void Restore_DifferentContentIdentity_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "2.0.0" };

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("targets content", exception.Message);
    }

    [Fact]
    public void Restore_NegativePlayerMoney_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { PlayerMoney = -1m };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_DuplicateServerIds_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            Servers = ImmutableArray.Create(
                CreateServer(homeId, "home"),
                CreateServer(homeId, "remote"))
        };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_ConnectionReferencesUnknownServer_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with
        {
            Connections = ImmutableArray.Create(
                new GameSaveConnectionSnapshot(homeId, Guid.NewGuid()))
        };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_InvalidClockState_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { SpeedMultiplier = double.NaN };

        Assert.Throws<GameSaveRestoreException>(
            () => new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_SnapshotWithRandomState_CarriesItToTheRestoredGame()
    {
        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(
            CreateSnapshot() with { RandomState = 123456789UL }, "nullbyte.default", "1.0.0");

        Assert.Equal(123456789UL, restored.RandomState);
    }

    [Fact]
    public void Restore_SnapshotWithoutRandomState_RestoresWithNone()
    {
        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance).Restore(CreateSnapshot(), "nullbyte.default", "1.0.0");

        Assert.Null(restored.RandomState);
    }

    private static GameSaveSnapshot CreateSnapshot() =>
        new(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1234.50m,
            TimeSpan.FromMinutes(11),
            TimeSpan.FromMinutes(1),
            1440,
            2,
            ImmutableArray.Create(
                CreateServer(homeId, "home") with { Money = 0m, MaximumMoney = 0m, HasRootAccess = true },
                CreateServer(remoteId, "remote")),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default",
            "1.0.0")
        {
            BotnetTotalEarned = 321.5,
            BotnetNodes = [new(3, 8, 2)]
        };

    private static GameSaveServerSnapshot CreateServer(Guid id, string hostname) =>
        new(id, hostname, 100m, 500m, 2, 3, 16, false);

    [Fact]
    public void Restore_OlderContentVersionWithMigration_MigratesToExpectedVersion()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "0.9.0", PlayerMoney = 10m };
        var restorer = new GameSaveRestorer(
            [new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => old with { PlayerMoney = old.PlayerMoney + 5m })], TestActivityCatalogProvider.Instance);

        var restored = restorer.Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(15m, restored.State.Player.Money);
    }

    [Fact]
    public void Restore_MigrationsChain_AppliesEachStepInOrder()
    {
        var order = new List<string>();
        var snapshot = CreateSnapshot() with { ContentVersion = "0.8.0" };
        var restorer = new GameSaveRestorer(
        [
            new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => { order.Add("0.9->1.0"); return old; }),
            new StubMigration("nullbyte.default", "0.8.0", "0.9.0", old => { order.Add("0.8->0.9"); return old; })
        ], TestActivityCatalogProvider.Instance);

        restorer.Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(new[] { "0.8->0.9", "0.9->1.0" }, order);
    }

    [Fact]
    public void Restore_MigrationReturnsWrongVersion_StampsTargetVersion()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "0.9.0" };
        var restorer = new GameSaveRestorer(
            [new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => old with { ContentVersion = "0.9.0" })], TestActivityCatalogProvider.Instance);

        var restored = restorer.Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(1234.50m, restored.State.Player.Money);
    }

    [Fact]
    public void Restore_NoMigrationPath_ThrowsRestoreExceptionAboutContentMismatch()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "0.5.0" };
        var restorer = new GameSaveRestorer(
            [new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => old)], TestActivityCatalogProvider.Instance);

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("targets content", exception.Message);
    }

    [Fact]
    public void Restore_MigrationForOtherContent_IsNotApplied()
    {
        var applied = false;
        var snapshot = CreateSnapshot() with { ContentId = "other.content", ContentVersion = "0.9.0" };
        var restorer = new GameSaveRestorer(
            [new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => { applied = true; return old; })], TestActivityCatalogProvider.Instance);

        Assert.Throws<GameSaveRestoreException>(
            () => restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
        Assert.False(applied);
    }

    [Fact]
    public void Restore_MigrationCycle_ThrowsRestoreException()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "0.8.0" };
        var restorer = new GameSaveRestorer(
        [
            new StubMigration("nullbyte.default", "0.8.0", "0.9.0", old => old),
            new StubMigration("nullbyte.default", "0.9.0", "0.8.0", old => old)
        ], TestActivityCatalogProvider.Instance);

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.Contains("cycle", exception.Message);
    }

    [Fact]
    public void Restore_MigrationThrows_WrapsInRestoreException()
    {
        var snapshot = CreateSnapshot() with { ContentVersion = "0.9.0" };
        var restorer = new GameSaveRestorer(
            [new StubMigration("nullbyte.default", "0.9.0", "1.0.0", _ => throw new InvalidOperationException("Broken."))], TestActivityCatalogProvider.Instance);

        var exception = Assert.Throws<GameSaveRestoreException>(
            () => restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Constructor_TwoMigrationsFromSameVersion_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => new GameSaveRestorer(
        [
            new StubMigration("nullbyte.default", "0.9.0", "1.0.0", old => old),
            new StubMigration("nullbyte.default", "0.9.0", "0.9.5", old => old)
        ], TestActivityCatalogProvider.Instance));
    }

    [Fact]
    public void Restore_DialogueHistory_PreservesCompletedChoicesAndPendingScenes()
    {
        var snapshot = CreateSnapshot() with
        {
            CompletedDialogueEntryIds = ["topic.saved"],
            CommittedDialogueChoices = [new GameSaveDialogueChoiceSetSnapshot("topic.saved", ["reply.finish"])],
            PendingDialogueSceneIds = ["scene.pending"]
        };
        var catalog = new NarrativeCatalog([], [],
        [
            new DialogueEntry("topic.saved", DialogueEntryKind.Topic, "act1", "system", "Saved topic", "root", null, null,
            [
                new DialogueNode("root", "Hello.", [new DialogueReply("reply.finish", "Goodbye.", null)], [])
            ]),
            new DialogueEntry("scene.pending", DialogueEntryKind.Scene, "act1", "system", "Pending scene", "root", "Incoming", null,
            [
                new DialogueNode("root", "A message.", [new DialogueReply("reply.finish", "Understood.", null)], [])
            ])
        ]);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(catalog));

        var restored = restorer.Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.True(restored.State.DialogueHistory.IsEntryCompleted("topic.saved"));
        Assert.Equal(["reply.finish"], restored.State.DialogueHistory.GetCommittedReplyIds("topic.saved").ToArray());
        Assert.True(restored.State.DialogueHistory.IsScenePending("scene.pending"));
    }

    [Fact]
    public void Restore_NarrativeDeliveryQueue_PreservesPendingAndAcknowledgedState()
    {
        var runId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        var snapshot = CreateSnapshot() with
        {
            ProgressionMode = "Tutorial",
            ProgressionRunId = runId,
            PendingNarrativeDeliveries =
            [
                new NarrativeDelivery("permanent:discovery.alpha", "discovery.alpha", "act-1", "discovery", "Permanent", NarrativeDeliveryScope.Permanent, 1),
                new NarrativeDelivery($"run:{runId:N}:event.alpha", "event.alpha", "act-1", "progression", "Run", NarrativeDeliveryScope.Run, 2)
            ],
            AcknowledgedNarrativeDeliveryIds = ["permanent:event.previous"]
        };

        var restored = new GameSaveRestorer(TestActivityCatalogProvider.Instance)
            .Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.Equal(snapshot.PendingNarrativeDeliveries, restored.NarrativeDeliveries!.Pending);
        Assert.Equal(snapshot.AcknowledgedNarrativeDeliveryIds, restored.NarrativeDeliveries.AcknowledgedIds);
    }

    [Fact]
    public void Restore_DialogueHistoryWithTerminalLeafReplyPath_PreservesCommittedChoices()
    {
        var snapshot = CreateSnapshot() with
        {
            CompletedDialogueEntryIds = ["scene.baseline"],
            CommittedDialogueChoices =
            [
                new GameSaveDialogueChoiceSetSnapshot("scene.baseline", ["why", "then-why-ask"])
            ]
        };
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(CreateBaselineDialogueCatalog()));

        var restored = restorer.Restore(snapshot, "nullbyte.default", "1.0.0");

        Assert.True(restored.State.DialogueHistory.IsEntryCompleted("scene.baseline"));
        Assert.Equal(
            ["why", "then-why-ask"],
            restored.State.DialogueHistory.GetCommittedReplyIds("scene.baseline").ToArray());
    }

    [Fact]
    public void Restore_DialogueHistoryWithNonTerminalReplyPath_RejectsSave()
    {
        var snapshot = CreateSnapshot() with
        {
            CompletedDialogueEntryIds = ["scene.baseline"],
            CommittedDialogueChoices =
            [
                new GameSaveDialogueChoiceSetSnapshot("scene.baseline", ["why"])
            ]
        };
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(CreateBaselineDialogueCatalog()));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_DialogueHistoryWithUnknownEntry_RejectsSave()
    {
        var snapshot = CreateSnapshot() with { CompletedDialogueEntryIds = ["dialogue.missing"] };
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(NarrativeCatalog.Empty));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_DialogueHistoryWithUnknownCommittedReply_RejectsSave()
    {
        var snapshot = CreateSnapshot() with
        {
            CompletedDialogueEntryIds = ["topic.saved"],
            CommittedDialogueChoices = [new GameSaveDialogueChoiceSetSnapshot("topic.saved", ["reply.missing"])]
        };
        var catalog = new NarrativeCatalog([], [],
        [
            new DialogueEntry("topic.saved", DialogueEntryKind.Topic, "act1", "system", "Saved topic", "root", null, null,
            [
                new DialogueNode("root", "Hello.", [new DialogueReply("reply.finish", "Goodbye.", null)], [])
            ])
        ]);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(catalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_TopicInPendingSceneCollection_RejectsSave()
    {
        var snapshot = CreateSnapshot() with { PendingDialogueSceneIds = ["topic.saved"] };
        var catalog = new NarrativeCatalog([], [],
        [
            new DialogueEntry("topic.saved", DialogueEntryKind.Topic, "act1", "system", "Saved topic", "root", null, null,
            [
                new DialogueNode("root", "Hello.", [new DialogueReply("reply.finish", "Goodbye.", null)], [])
            ])
        ]);
        var restorer = new GameSaveRestorer(
            [], TestActivityCatalogProvider.Instance,
            narrativeCatalogProvider: new StubNarrativeCatalogProvider(catalog));

        Assert.Throws<GameSaveRestoreException>(() =>
            restorer.Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    [Fact]
    public void Restore_DialogueHistoryWithPendingCompletedScene_RejectsSave()
    {
        var snapshot = CreateSnapshot() with
        {
            CompletedDialogueEntryIds = ["scene.invalid"],
            PendingDialogueSceneIds = ["scene.invalid"]
        };

        Assert.Throws<GameSaveRestoreException>(() =>
            new GameSaveRestorer(TestActivityCatalogProvider.Instance)
                .Restore(snapshot, "nullbyte.default", "1.0.0"));
    }

    private static NarrativeCatalog CreateBaselineDialogueCatalog() =>
        new([], [],
        [
            new DialogueEntry("scene.baseline", DialogueEntryKind.Scene, "act-1", "initialization",
                "Process baseline", "root", "Incoming", null,
            [
                new DialogueNode("root", "Did NB-0001 author this process?",
                [
                    new DialogueReply("yes", "Yes.", "yes-node"),
                    new DialogueReply("define", "Define author.", "define-node"),
                    new DialogueReply("why", "Why does that matter?", "why-node")
                ], []),
                new DialogueNode("yes-node", "Recorded.", [], []),
                new DialogueNode("define-node", "Author: the originating process.", [], []),
                new DialogueNode("why-node", "Audit completeness. Correction. It may not matter.",
                [
                    new DialogueReply("then-why-ask", "Then why ask?", "why-ask-node"),
                    new DialogueReply("understood", "Understood.", null)
                ], []),
                new DialogueNode("why-ask-node", "I do not have a reason on file. The query is closed.", [], [])
            ])
        ]);

    private sealed class StubMigration(
        string contentId,
        string fromVersion,
        string toVersion,
        Func<GameSaveSnapshot, GameSaveSnapshot> migrate) : IGameSaveMigration
    {
        public string ContentId => contentId;
        public string FromVersion => fromVersion;
        public string ToVersion => toVersion;
        public GameSaveSnapshot Migrate(GameSaveSnapshot snapshot) => migrate(snapshot);
    }

    private sealed class StubNarrativeCatalogProvider(NarrativeCatalog catalog) : INarrativeCatalogProvider
    {
        public NarrativeCatalog Load() => catalog;
    }

    private sealed class StubProgramCatalogProvider(ProgramCatalog catalog) : IProgramCatalogProvider
    {
        public ProgramCatalog Load() => catalog;
    }

    private sealed class StubProgressionCatalogProvider(ProgressionCatalog catalog) : IProgressionCatalogProvider
    {
        public ProgressionCatalog Load() => catalog;
    }
}
