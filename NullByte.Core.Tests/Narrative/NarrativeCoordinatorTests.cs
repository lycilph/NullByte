using NullByte.Content;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;
using NullByte.Core.Narrative;
using NullByte.Core.Narrative.Dialogue;
using NullByte.Core.Services;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Narrative;

public sealed class NarrativeCoordinatorTests
{
    [Fact]
    public void Initialize_TutorialUnlocksOnlyPlayerInspectionAndPublishesOnce()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        coordinator.Initialize();
        coordinator.Initialize();

        Assert.True(world.State.Narrative.HasCapability("player.inspect"));
        Assert.False(world.State.Narrative.HasCapability("host.controls"));
        Assert.Single(messages);
        Assert.Equal("system.initialization", messages[0].Id);
        Assert.Contains("tutorial.initialization.complete", world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void Initialize_FreeplayDoesNotPublishOrUnlockTutorialCapabilities()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        world.State.Narrative.Mode = NarrativeProgressionMode.Freeplay;
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        coordinator.Initialize();
        coordinator.StatusUsed();
        world.NetworkService.Scan("home");

        Assert.Empty(messages);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
        Assert.Empty(world.State.Narrative.UnlockedCapabilities);
    }

    [Fact]
    public void StatusUsed_UnlocksHostControlsAndPublishesOnlyOnce()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        coordinator.StatusUsed();
        coordinator.StatusUsed();

        Assert.True(world.State.Narrative.HasCapability("host.controls"));
        Assert.Single(messages);
        Assert.Equal("system.host-controls", messages[0].Id);
    }

    [Fact]
    public void StatusUsed_UsesAuthoredCapabilityRelationships()
    {
        var definition = new ProgressionContentDefinition
        {
            Capabilities =
            [
                new ProgressionCapabilityDefinition { Id = "host.controls" },
                new ProgressionCapabilityDefinition { Id = "network.scan" }
            ],
            Milestones =
            [
                new ProgressionMilestoneDefinition
                {
                    Id = "tutorial.status.used",
                    GameplayEventId = "player.status-used",
                    NarrativeEntryId = "system.host-controls"
                }
            ],
            Relationships =
            [
                new ProgressionRelationshipDefinition
                {
                    From = "tutorial.status.used",
                    To = "host.controls",
                    Kind = ProgressionRelationshipKind.Grants
                }
            ]
        };
        var progression = new ProgressionRuntimeCatalog(definition, NarrativeContentFactory.CreateDefault().Entries);
        var content = new NarrativeContentCatalog(NarrativeContentFactory.CreateDefault().Entries, progression: progression);
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService, content);

        coordinator.StatusUsed();

        Assert.True(world.State.Narrative.HasCapability("host.controls"));
        Assert.False(world.State.Narrative.HasCapability("network.scan"));
        Assert.Contains("tutorial.status.used", world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FirstScanWithNewDiscovery_UnlocksAnalysisButRepeatedScanDoesNotRepublish()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            ProgressionMode = NarrativeProgressionMode.Tutorial,
            Servers = [TestServers.Home(), TestServers.Create("n00dles")]
        });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        world.NetworkService.Scan("home");
        world.NetworkService.Scan("home");

        Assert.True(world.State.Narrative.HasCapability("network.analyze"));
        Assert.Single(messages);
        Assert.Equal("system.network-discovered", messages[0].Id);
        Assert.Contains("n00dles", messages[0].Text);
        Assert.Contains("Network scan complete.", messages[0].Text);
    }

    [Fact]
    public void SuccessfulNuke_UnlocksServerOperations()
    {
        var target = TestServers.Create("n00dles", hasRootAccess: false);
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial, Servers = [TestServers.Home(), target] });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        var result = world.ServerActions.Nuke(target.Hostname);

        Assert.True(result.Succeeded);
        Assert.True(world.State.Narrative.HasCapability("server.operations"));
        Assert.True(world.State.Narrative.HasCapability("server.backdoor"));
        Assert.False(world.State.Narrative.HasCapability("files.navigation"));
        Assert.False(world.State.Narrative.HasCapability("files.manage"));
        Assert.Single(messages);
        Assert.Equal("system.root-access", messages[0].Id);
        Assert.Contains("n00dles", messages[0].Text);
        Assert.Contains("Host security is now under your control.", messages[0].Text);
    }

    [Fact]
    public async Task SuccessfulHack_UnlocksFileManagementButNotScriptExecution()
    {
        var target = TestServers.Create(
            "n00dles",
            maximumMoney: 100_000,
            startingMoney: 50_000,
            baseDifficulty: 1,
            minimumSecurity: 1,
            startingSecurity: 1,
            hasRootAccess: true);
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            ProgressionMode = NarrativeProgressionMode.Tutorial,
            Servers = [TestServers.Home(), target],
            Random = TestRandom.Always(0)
        });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        var hack = world.ServerActions.HackAsync(target.Hostname, cancellationToken: TestContext.Current.CancellationToken);
        world.Advance(world.HackingFormulas.CalculateHackDuration(world.Player, target));
        var result = await hack;

        Assert.True(result.Succeeded);
        Assert.True(world.State.Narrative.HasCapability("files.navigation"));
        Assert.True(world.State.Narrative.HasCapability("files.read"));
        Assert.True(world.State.Narrative.HasCapability("files.manage"));
        Assert.False(world.State.Narrative.HasCapability("scripts.execute"));
        Assert.Single(messages);
        Assert.Equal("system.first-external-action", messages[0].Id);
        Assert.DoesNotContain("run <file>", messages[0].Text);
    }

    [Fact]
    public void FirstCreatedFile_UnlocksScriptExecutionButDirectoryAndUpdatesDoNot()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        world.State.FileSystem.WriteFile("home", "existing.txt", "initial");
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        world.State.FileSystem.CreateDirectory("home", "scripts");
        world.State.FileSystem.WriteFile("home", "existing.txt", "updated");

        Assert.False(world.State.Narrative.HasCapability("scripts.execute"));
        Assert.Empty(messages);

        world.State.FileSystem.WriteFile("home", "scripts/first.cx", "nb.Hack();");
        world.State.FileSystem.WriteFile("home", "scripts/first.cx", "nb.Grow();");
        world.State.FileSystem.WriteFile("home", "scripts/second.cx", "nb.Weaken();");

        Assert.True(world.State.Narrative.HasCapability("scripts.execute"));
        Assert.Contains("tutorial.files.first-created", world.State.Narrative.CompletedMilestones);
        Assert.Single(messages);
        Assert.Equal("system.first-file-created", messages[0].Id);
        Assert.Contains("scripts/first.cx", messages[0].Text);
    }

    [Fact]
    public void FirstCreatedFile_InFreeplayDoesNotPublishTutorialProgression()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Freeplay });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        world.State.FileSystem.WriteFile("home", "first.txt", "content");

        Assert.Empty(world.State.Narrative.UnlockedCapabilities);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
        Assert.Empty(messages);
    }

    [Fact]
    public void FirstCloudServerPurchase_PublishesExpansionObservationOnlyOnce()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            ProgressionMode = NarrativeProgressionMode.Tutorial,
            Money = 500_000
        });
        var coordinator = new NarrativeCoordinator(
            world.State, world.NetworkService, world.ServerActions, cloudServers: world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        var first = world.CloudServerService.Purchase("cloud-one");
        var second = world.CloudServerService.Purchase("cloud-two");

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);
        Assert.Single(messages);
        Assert.Equal("system.cloud-expansion", messages[0].Id);
        Assert.Contains("cloud-one", messages[0].Text);
        Assert.Contains("remain archived", messages[0].Text);
        Assert.Contains("tutorial.expansion.first-cloud-server", world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void MessageObserverFailure_DoesNotBreakGameplayEvent()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            ProgressionMode = NarrativeProgressionMode.Tutorial,
            Servers = [TestServers.Home(), TestServers.Create("n00dles")]
        });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        coordinator.MessagePublished += _ => throw new InvalidOperationException("observer failed");

        var discovered = world.NetworkService.Scan("home");

        Assert.NotEmpty(discovered);
        Assert.True(world.State.Narrative.HasCapability("network.analyze"));
        Assert.Contains("tutorial.network.first-scan", world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void Dispose_DetachesGameplayEventSubscriptions()
    {
        var target = TestServers.Create("n00dles", hasRootAccess: false);
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions
        {
            ProgressionMode = NarrativeProgressionMode.Tutorial,
            Servers = [TestServers.Home(), target]
        });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        coordinator.Dispose();
        world.ServerActions.Nuke(target.Hostname);
        world.State.FileSystem.WriteFile("home", "after-dispose.txt", "content");

        Assert.Empty(messages);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FileRead_DefaultCatalogRecordsFirstRecoveredDiscovery()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);

        Assert.True(coordinator.FileRead("N00DLES", "/etc/system/profile.cfg"));
        Assert.False(coordinator.FileRead("n00dles", "etc/system/profile.cfg"));

        Assert.Contains("archive.project-profile", world.State.Narrative.DiscoveredDiscoveries);
        Assert.Empty(world.State.Narrative.UnlockedCapabilities);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FileRead_PublishesDiscoveryMessageOnce()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var catalog = new NarrativeContentCatalog([],
        [
            new NarrativeDiscovery(
                "archive.record",
                "home",
                "archive/record.log",
                NarrativeDiscoveryRequirement.Optional,
                "Recovered record: this file predates the current runtime.")
        ]);
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService, catalog);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        Assert.True(coordinator.FileRead("home", "archive/record.log"));
        Assert.False(coordinator.FileRead("home", "archive/record.log"));

        Assert.Single(messages);
        Assert.Equal("archive.record", messages[0].Id);
        Assert.Equal("Recovered record: this file predates the current runtime.", messages[0].Text);
        Assert.Contains("archive.record", world.State.Narrative.DiscoveredDiscoveries);
        Assert.Contains("archive.record", world.State.Narrative.DeliveredMessages);
    }

    [Fact]
    public void FileRead_RecordsOptionalAndRequiredDiscoveriesOnceWithoutUnlockingCapabilities()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var catalog = new NarrativeContentCatalog([],
        [
            new NarrativeDiscovery("archive.optional", "home", "archive/optional.log", NarrativeDiscoveryRequirement.Optional),
            new NarrativeDiscovery("archive.required", "home", "archive/required.log", NarrativeDiscoveryRequirement.Required)
        ]);
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService, catalog);

        Assert.True(coordinator.FileRead("home", "archive/optional.log"));
        Assert.False(coordinator.FileRead("home", "/archive/optional.log"));
        Assert.True(coordinator.FileRead("home", "archive/required.log"));

        Assert.Contains("archive.optional", world.State.Narrative.DiscoveredDiscoveries);
        Assert.Contains("archive.required", world.State.Narrative.DiscoveredDiscoveries);
        Assert.Empty(world.State.Narrative.UnlockedCapabilities);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FileRead_AlsoRecordsDiscoveriesInFreeplay()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        world.State.Narrative.Mode = NarrativeProgressionMode.Freeplay;
        var catalog = new NarrativeContentCatalog([],
        [new NarrativeDiscovery("archive.record", "home", "archive/record.log", NarrativeDiscoveryRequirement.Optional)]);
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService, catalog);

        Assert.True(coordinator.FileRead("home", "archive/record.log"));
        Assert.Contains("archive.record", world.State.Narrative.DiscoveredDiscoveries);
        Assert.Empty(world.State.Narrative.CompletedMilestones);
    }

    private sealed record Rig(CoreTestWorld World, NarrativeCoordinator Coordinator, DialogueService Dialogue, List<NarrativeMessage> Messages);

    private static Rig CreateRig(CoreTestOptions? options = null)
    {
        var world = CoreTestSetup.CreateWorld(options ?? new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial, Money = 100_000 });
        var dialogue = new DialogueService(world.State.Narrative);
        var coordinator = new NarrativeCoordinator(
            world.State,
            world.NetworkService,
            world.ServerActions,
            world.CloudServerService,
            botnet: world.BotnetService,
            activities: world.ActivityService,
            dialogue: dialogue);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        return new Rig(world, coordinator, dialogue, messages);
    }

    [Fact]
    public void FirstBotnetNodePurchase_UnlocksCloudServersAndPublishesOnlyOnce()
    {
        var rig = CreateRig();
        Assert.False(rig.World.State.Narrative.HasCapability("cloud.purchase"));

        Assert.True(rig.World.BotnetService.PurchaseNode().Succeeded);
        Assert.True(rig.World.BotnetService.PurchaseNode().Succeeded);

        var message = Assert.Single(rig.Messages);
        Assert.Equal("system.first-botnet-node", message.Id);
        Assert.Contains("node 1", message.Text);
        Assert.Contains("No policy matches", message.Text);
        Assert.Contains("tutorial.expansion.first-botnet-node", rig.World.State.Narrative.CompletedMilestones);
        Assert.True(rig.World.State.Narrative.HasCapability("cloud.inspect"));
        Assert.True(rig.World.State.Narrative.HasCapability("cloud.purchase"));
        Assert.True(rig.World.State.Narrative.HasCapability("cloud.manage"));
    }

    [Fact]
    public void AFailedBotnetPurchase_DoesNotCount()
    {
        var rig = CreateRig(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial, Money = 0 });

        Assert.False(rig.World.BotnetService.PurchaseNode().Succeeded);

        Assert.Empty(rig.Messages);
        Assert.False(rig.World.State.Narrative.HasCapability("cloud.inspect"));
    }

    [Fact]
    public void FirstScript_OpensTheSystemChannelButNoLongerUnlocksCloudServers()
    {
        var rig = CreateRig();

        rig.Coordinator.ScriptStarted();

        Assert.True(rig.World.State.Narrative.HasCapability("system.dialog"));
        Assert.True(rig.World.State.Narrative.HasCapability("botnet.purchase"));
        Assert.True(rig.World.State.Narrative.HasCapability("activities.work"));
        Assert.False(rig.World.State.Narrative.HasCapability("cloud.inspect"));
        Assert.False(rig.World.State.Narrative.HasCapability("cloud.purchase"));
        Assert.False(rig.World.State.Narrative.HasCapability("cloud.manage"));
    }

    [Fact]
    public void FirstScript_IsFollowedByTheNoticeOfTheFirstScene_OnlyOnce()
    {
        var rig = CreateRig();

        rig.Coordinator.ScriptStarted();
        rig.Coordinator.ScriptStarted();

        Assert.Equal(["system.first-script", "dialogue.pending.scene.baseline"], rig.Messages.Select(message => message.Id));
        Assert.Contains("Use: system", rig.Messages[1].Text);
        Assert.Contains("dialogue.pending.scene.baseline", rig.World.State.Narrative.DeliveredMessages);
    }

    [Fact]
    public void FirstCloudServer_AnnouncesTheSelectionScene()
    {
        var rig = CreateRig(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial, Money = 500_000 });

        Assert.True(rig.World.CloudServerService.Purchase("cloud-one").Succeeded);

        Assert.Equal(["system.cloud-expansion", "dialogue.pending.scene.selection"], rig.Messages.Select(message => message.Id));
    }

    [Fact]
    public void FirstStudy_PublishesOnceWhenACourseStarts()
    {
        var rig = CreateRig();

        Assert.True(rig.World.ActivityService.StartCourse(FacilityKind.University, "computer-science").Succeeded);
        rig.World.ActivityService.Stop();
        Assert.True(rig.World.ActivityService.StartCourse(FacilityKind.University, "computer-science").Succeeded);

        var message = Assert.Single(rig.Messages);
        Assert.Equal("system.first-study", message.Id);
        Assert.Contains("computer-science", message.Text);
        Assert.Contains("discovery.activities.first-study", rig.World.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FirstTraining_IsNotTheSameMilestoneAsStudy()
    {
        var rig = CreateRig();

        Assert.True(rig.World.ActivityService.StartCourse(FacilityKind.Gym, "strength").Succeeded);

        var message = Assert.Single(rig.Messages);
        Assert.Equal("system.first-training", message.Id);
        Assert.Contains("assumes a physical form", message.Text);
        Assert.DoesNotContain("discovery.activities.first-study", rig.World.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void FirstWork_NamesTheCompanyAndCareer()
    {
        var rig = CreateRig();

        Assert.True(rig.World.ActivityService.StartWork("pixelworks", "software").Succeeded);

        var message = Assert.Single(rig.Messages);
        Assert.Equal("system.first-work", message.Id);
        Assert.Contains("software at pixelworks", message.Text);
    }

    [Fact]
    public void AFailedActivityStart_DoesNotCount()
    {
        var rig = CreateRig();

        Assert.False(rig.World.ActivityService.StartCourse(FacilityKind.University, "no-such-course").Succeeded);
        Assert.False(rig.World.ActivityService.StartWork("no-such-company").Succeeded);

        Assert.Empty(rig.Messages);
    }

    [Fact]
    public void FirstCrime_NeedsASuccessfulAttempt()
    {
        var rig = CreateRig();
        var crime = (CrimeActivity)rig.World.ActivityService.StartCrime("shoplift").Activity!;
        var rewards = new CrimeRewards(0, new Dictionary<SkillKind, double>());

        rig.World.ActivityService.RaiseCrimeAttempted(new CrimeAttempt(crime, Succeeded: false, Chance: 0.5, rewards));

        Assert.Empty(rig.Messages);
        Assert.DoesNotContain("discovery.activities.first-crime", rig.World.State.Narrative.CompletedMilestones);

        rig.World.ActivityService.RaiseCrimeAttempted(new CrimeAttempt(crime, Succeeded: true, Chance: 0.5, rewards));
        rig.World.ActivityService.RaiseCrimeAttempted(new CrimeAttempt(crime, Succeeded: true, Chance: 0.5, rewards));

        var message = Assert.Single(rig.Messages);
        Assert.Equal("system.first-crime", message.Id);
        Assert.Contains("shoplift", message.Text);
    }

    [Fact]
    public void ActivityMilestones_AreIgnoredInFreeplay()
    {
        var rig = CreateRig(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Freeplay, Money = 100_000 });

        rig.World.ActivityService.StartWork("pixelworks", "software");
        rig.World.BotnetService.PurchaseNode();

        Assert.Empty(rig.Messages);
        Assert.Empty(rig.World.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void TheObjectiveScene_IsAnnouncedAfterTheSecondActivityMilestone()
    {
        var rig = CreateRig();

        rig.World.ActivityService.StartCourse(FacilityKind.University, "computer-science");
        rig.World.ActivityService.Stop();
        Assert.DoesNotContain(rig.Messages, message => message.Id == "dialogue.pending.scene.objective");

        rig.World.ActivityService.StartWork("pixelworks", "software");

        Assert.Equal(
            ["system.first-study", "system.first-work", "dialogue.pending.scene.objective"],
            rig.Messages.Select(message => message.Id));
    }

    [Fact]
    public void Initialize_AnnouncesAScenePendingFromAnEarlierSession_Once()
    {
        var rig = CreateRig();
        rig.World.State.Narrative.CompleteMilestone("tutorial.expansion.first-script");
        rig.World.State.Narrative.UnlockCapability("system.dialog");

        rig.Coordinator.Initialize();
        rig.Coordinator.Initialize();

        Assert.Equal(1, rig.Messages.Count(message => message.Id == "dialogue.pending.scene.baseline"));
    }

    [Fact]
    public void ASceneThatWasAlreadyFinished_IsNotAnnouncedAgain()
    {
        var rig = CreateRig();
        rig.World.State.Narrative.CompleteMilestone("tutorial.expansion.first-script");
        rig.World.State.Narrative.CompleteDialogue("scene.baseline");

        rig.Coordinator.Initialize();

        Assert.DoesNotContain(rig.Messages, message => message.Id == "dialogue.pending.scene.baseline");
    }

    [Fact]
    public void WithoutADialogueService_NoSceneIsEverAnnounced()
    {
        var world = CoreTestSetup.CreateWorld(new CoreTestOptions { ProgressionMode = NarrativeProgressionMode.Tutorial });
        var coordinator = new NarrativeCoordinator(world.State, world.NetworkService, world.ServerActions, world.CloudServerService);
        var messages = new List<NarrativeMessage>();
        coordinator.MessagePublished += messages.Add;

        coordinator.ScriptStarted();

        Assert.Equal(["system.first-script"], messages.Select(message => message.Id));
    }

    [Fact]
    public void Dispose_AlsoDetachesTheBotnetAndActivityEvents()
    {
        var rig = CreateRig();

        rig.Coordinator.Dispose();
        rig.World.BotnetService.PurchaseNode();
        rig.World.ActivityService.StartWork("pixelworks", "software");

        Assert.Empty(rig.Messages);
        Assert.Empty(rig.World.State.Narrative.CompletedMilestones);
    }

    [Fact]
    public void TheJournal_ListsCloudAndSystemGuidanceOnlyOnceTheyAreUnlocked()
    {
        var rig = CreateRig();
        Assert.DoesNotContain(rig.Coordinator.GetTutorialGuide(), message => message.Id is "journal.cloud" or "journal.system");

        rig.Coordinator.ScriptStarted();
        var afterScript = rig.Coordinator.GetTutorialGuide();

        Assert.Contains(afterScript, message => message.Id == "journal.system");
        Assert.DoesNotContain(afterScript, message => message.Id == "journal.cloud");
        Assert.DoesNotContain("cloud", afterScript.Single(message => message.Id == "journal.expansion").Text);

        rig.World.BotnetService.PurchaseNode();

        Assert.Contains(rig.Coordinator.GetTutorialGuide(), message => message.Id == "journal.cloud");
    }
}
