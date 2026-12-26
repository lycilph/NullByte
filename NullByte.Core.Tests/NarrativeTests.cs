using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class NarrativeTests
{
    [Fact]
    public void TemplateRenderer_RendersAllLegacyPlaceholders()
    {
        var hack = new HackCompleted(1, "n00dles", true, 12.5m, 3d, 1d);
        Assert.Equal(
            "Operation completed: n00dles\n\nFunds transferred: 12.5\nThe operation was successful.",
            Render(EventRules.FirstExternalActionEntryId, hack));

        Assert.Equal(
            "Network scan complete.\n\nDiscovered hosts: n00dles, kiosk-04\nRemote systems can now be inspected.\n\nAvailable command: analyze <host>",
            Render(EventRules.NetworkDiscoveredEntryId, new ServersDiscovered(["n00dles", "kiosk-04"])));

        Assert.Contains("Analysis complete: kiosk-04", Render(
            EventRules.NetworkAnalyzedEntryId,
            new AnalyzeCompleted(1, new AnalyzeResult("kiosk-04", false, false, 0, [], 0m, 0m, 1d, 1d, 1, 1d, 1d, 4d))));
        Assert.Contains("Connection established: kiosk-04", Render(EventRules.NetworkConnectedEntryId, new ServerConnected("kiosk-04", "home")));
        Assert.Contains("Administrative access acquired: kiosk-04", Render(EventRules.RootAccessEntryId, new RootAccessGranted("kiosk-04")));
        Assert.Contains("Backdoor installed: kiosk-04", Render(EventRules.BackdoorInstalledEntryId, new BackdoorCompleted(1, "kiosk-04")));
        Assert.Contains(
            "Cloud server acquired: cloud-one\n\nAllocated memory: 8 GB\nPurchase cost: 100000",
            Render(EventRules.CloudServerPurchasedEntryId, new CloudServerPurchased(default, "cloud-one", 8, 100_000m)));
        Assert.Contains(
            "File created: a.txt\n\nLocation: notes/a.txt\nHost: home",
            Render(EventRules.FileCreatedEntryId, new FileCreated("home", "notes/a.txt", false)));
        Assert.Contains(
            "Botnet node acquired: 0\n\nPurchase cost: 1000",
            Render(EventRules.BotnetNodePurchasedEntryId, new BotnetNodePurchased(0, 1000m)));
        Assert.Contains(
            "Activity started: Study\n\nDefinition: algorithms",
            Render(EventRules.ActivityStartedEntryId, new ActivityStarted(
                new ActivityTarget.Study("algorithms", "rothman-university"),
                ActivityMode.Focused)));
        Assert.Contains(
            "Activity started: Training\n\nDefinition: course",
            Render(EventRules.ActivityStartedEntryId, new ActivityStarted(
                new ActivityTarget.Training("course", "gym"),
                ActivityMode.Focused)));
        Assert.Contains(
            "Activity started: Work\n\nDefinition: omnitech",
            Render(EventRules.ActivityStartedEntryId, new ActivityStarted(
                new ActivityTarget.CompanyWork("omnitech", "software", "intern"),
                ActivityMode.Focused)));
        Assert.Contains(
            "Operation completed: mug\n\nReward: 150",
            Render(EventRules.CrimeCompletedEntryId, new CrimeCompleted(
                "mug",
                true,
                150m,
                TestContent.HackingRates(1d))));
        Assert.Contains(
            "Script launched: scripts/hello.cs\n\nHost: home\nThreads: 1\nRAM: 0 GB",
            Render(EventRules.ScriptStartedEntryId, new ScriptStarted("home", "scripts/hello.cs", 1, 0d)));
    }

    [Fact]
    public void TemplateRenderer_PreservesUnknownTokens()
    {
        var rendered = TemplateRenderer.Render(
            "Breach {Unknown} on {TargetHostname}.",
            new HackCompleted(1, "n00dles", true, 1m, 1d, 1d));

        Assert.Equal("Breach {Unknown} on n00dles.", rendered);
    }

    [Fact]
    public void Tutorial_Status_MilestoneGrantsAndNarrativeEntryAreOrderedAndImmediate()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Mode = ProgressionMode.Tutorial });
        engine.Commit();

        var result = engine.ExecuteCommand(new RecordStatusInspectedCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess, result.Message);
        Assert.Collection(
            publication.Events,
            item => Assert.IsType<StatusInspected>(item),
            item =>
            {
                var applied = Assert.IsType<RuleApplied>(item);
                Assert.Equal(NarrativeMilestoneIds.StatusUsed, applied.RuleId);
                Assert.Equal(Lifetime.Run, applied.Lifetime);
            },
            item => Assert.Equal(UnlockIds.HostControls, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal(UnlockIds.NetworkScan, Assert.IsType<UnlockGranted>(item).UnlockId),
            item => Assert.Equal(UnlockIds.PlayerProfile, Assert.IsType<UnlockGranted>(item).UnlockId),
            item =>
            {
                var applied = Assert.IsType<RuleApplied>(item);
                Assert.Equal(EventRules.HostControlsEntryId, applied.RuleId);
            },
            item =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(item);
                Assert.Equal(EventRules.HostControlsEntryId, added.DefinitionId);
                Assert.Equal(Lifetime.Run, added.Lifetime);
                Assert.StartsWith("Status inspection complete.", added.Text, StringComparison.Ordinal);
            });
        Assert.Contains(UnlockIds.HostControls, publication.View.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.NetworkScan, publication.View.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.PlayerProfile, publication.View.Unlocks.Unlocked);
    }

    [Fact]
    public void Tutorial_FirstScript_AppliesMilestoneLogsEntryAndQueuesSceneInOrder()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Mode = ProgressionMode.Tutorial });
        engine.Commit();

        var result = engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs", 1, 0d),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess, result.Message);
        var sceneQueuedIndex = Array.FindIndex(publication.Events.ToArray(), gameEvent => gameEvent is DialogueSceneQueued);
        var appliedIndexes = publication.Events
            .Select((gameEvent, index) => (gameEvent, index))
            .Where(item => item.gameEvent is RuleApplied)
            .ToDictionary(item => ((RuleApplied)item.gameEvent).RuleId, item => item.index);
        var narrativeIndex = publication.Events.ToList().FindIndex(
            gameEvent => gameEvent is NarrativeEntryAdded { DefinitionId: EventRules.ScriptStartedEntryId });
        var unlockIndexes = publication.Events
            .Select((gameEvent, index) => (gameEvent, index))
            .Where(item => item.gameEvent is UnlockGranted)
            .Select(item => (Unlock: ((UnlockGranted)item.gameEvent).UnlockId, item.index))
            .ToArray();

        Assert.Equal(1, appliedIndexes[NarrativeMilestoneIds.ExpansionFirstScript]);
        string[] expectedUnlocks =
        [
            UnlockIds.ScriptsInspect,
            UnlockIds.ScriptsControl,
            UnlockIds.BotnetInspect,
            UnlockIds.BotnetPurchase,
            UnlockIds.BotnetUpgrade,
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesWork,
            UnlockIds.ActivitiesCrime,
            UnlockIds.ActivitiesManage,
            UnlockIds.SystemDialog
        ];
        Assert.Equal(expectedUnlocks, unlockIndexes.Select(item => item.Unlock));
        Assert.True(unlockIndexes.Max(item => item.index) < narrativeIndex);
        Assert.True(appliedIndexes[EventRules.ScriptStartedEntryId] < narrativeIndex);
        Assert.True(narrativeIndex < sceneQueuedIndex);

        var added = Assert.IsType<NarrativeEntryAdded>(publication.Events[narrativeIndex]);
        Assert.Equal(
            "Script launched: scripts/hello.cs\n\nHost: home\nThreads: 1\nRAM: 0 GB",
            added.Text);
        var queued = Assert.IsType<DialogueSceneQueued>(publication.Events[sceneQueuedIndex]);
        Assert.Equal("scene.baseline", queued.EntryId);
        Assert.Equal("I have a query regarding the new process.\n\nUse: system", queued.PendingNotice);
        var scene = Assert.Single(publication.View.Narrative.QueuedDialogueScenes);
        Assert.Equal("scene.baseline", scene.EntryId);
    }

    [Fact]
    public void Tutorial_RepeatedScriptStart_IsIdempotentForMilestonesEntriesAndScenes()
    {
        var setup = TestSetup.Starter with { Mode = ProgressionMode.Tutorial };
        var engine = TestGame.CreateEngine(setup);
        Assert.True(engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal).IsSuccess);
        engine.Commit();

        var repeated = engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/other.cs"),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(repeated.IsSuccess);
        Assert.IsType<ScriptStarted>(Assert.Single(publication.Events));
        Assert.Equal(2, publication.View.Narrative.Entries.Length);
        Assert.Single(publication.View.Narrative.QueuedDialogueScenes);
    }

    [Fact]
    public void Freeplay_SkipsTutorialMilestonesAndNarrativeEvents()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();

        var result = engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.IsType<ScriptStarted>(Assert.Single(publication.Events));
        Assert.Empty(publication.View.Narrative.Entries);
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
    }

    [Fact]
    public void Tutorial_DiscoveryRead_RecordsOnceLogsMessageAndKeepsFileReadable()
    {
        var setup = TestSetup.Starter with
        {
            Mode = ProgressionMode.Tutorial,
            InitialUnlocks = [UnlockIds.NetworkScan, UnlockIds.NetworkConnect, UnlockIds.FilesRead],
            Files =
            [
                .. TestSetup.Starter.Files,
                new InitialFile(TestSetup.N00dlesId, "etc/system/profile.cfg", "profile body")
            ]
        };
        var engine = TestGame.CreateEngine(setup);
        Assert.True(engine.ExecuteCommand(new ScanCommand(), Actor.Terminal).IsSuccess);
        Assert.True(engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var read = engine.ExecuteCommand(new ReadFileCommand("etc/system/profile.cfg"), Actor.Terminal);
        var first = engine.Commit();

        Assert.True(read.IsSuccess, read.Message);
        Assert.Equal("profile body", read.Value!.Content);
        Assert.Contains(first.Events, gameEvent => gameEvent is DiscoveryRecorded { DiscoveryId: "archive.worker-pool" });
        var added = Assert.Single(
            first.Events.OfType<NarrativeEntryAdded>(),
            gameEvent => gameEvent.DefinitionId == "archive.worker-pool");
        Assert.Equal(Lifetime.Permanent, added.Lifetime);
        Assert.Equal(["archive.worker-pool"], first.View.Narrative.Discoveries);
        Assert.Contains(first.View.Narrative.Entries, entry => entry.DefinitionId == "archive.worker-pool");
        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "topic.orpheus");

        var secondRead = engine.ExecuteCommand(new ReadFileCommand("etc/system/profile.cfg"), Actor.Terminal);
        var second = engine.Commit();
        Assert.True(secondRead.IsSuccess);
        Assert.DoesNotContain(second.Events, gameEvent => gameEvent is DiscoveryRecorded);
        Assert.Single(
            second.View.Narrative.Entries,
            entry => entry.DefinitionId == "archive.worker-pool");

        var failed = engine.ExecuteCommand(new ReadFileCommand("etc/system/missing.cfg"), Actor.Terminal);
        var failedPublication = engine.Commit();
        Assert.False(failed.IsSuccess);
        Assert.Empty(failedPublication.Events);
        var query = engine.ExecuteQuery(new GetFileContentQuery("n00dles", "etc/system/profile.cfg"));
        Assert.NotNull(query);
        Assert.Equal("profile body", query!.Content);
    }

    [Fact]
    public void Freeplay_DiscoveryRead_RecordsWithoutTutorialMessage()
    {
        var setup = TestSetup.Starter with
        {
            Files =
            [
                .. TestSetup.Starter.Files,
                new InitialFile(TestSetup.N00dlesId, "etc/system/profile.cfg", "profile body")
            ]
        };
        var engine = TestGame.CreateEngine(setup);
        Assert.True(engine.ExecuteCommand(new ScanCommand(), Actor.Terminal).IsSuccess);
        Assert.True(engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal).IsSuccess);
        engine.Commit();

        var read = engine.ExecuteCommand(new ReadFileCommand("etc/system/profile.cfg"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(read.IsSuccess);
        Assert.Contains(publication.Events, gameEvent => gameEvent is DiscoveryRecorded { DiscoveryId: "archive.worker-pool" });
        Assert.DoesNotContain(
            publication.Events,
            gameEvent => gameEvent is NarrativeEntryAdded { DefinitionId: "archive.worker-pool" });
        Assert.Empty(publication.View.Narrative.Entries);
        Assert.Equal(["archive.worker-pool"], publication.View.Narrative.Discoveries);
        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "topic.orpheus");
    }

    private static string Render(string entryId, GameEvent gameEvent)
    {
        var entry = TestContent.Starter.FindNarrativeEntry(entryId);
        Assert.NotNull(entry);
        return TemplateRenderer.Render(entry!.TextTemplate, gameEvent);
    }
}
