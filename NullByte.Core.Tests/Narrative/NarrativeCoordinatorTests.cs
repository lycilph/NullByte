using NullByte.Core.Domain;
using NullByte.Core.Narrative;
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

}