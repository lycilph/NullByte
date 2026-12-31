using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Scripting.Tests.Infrastructure;
using System.Reactive.Linq;

namespace NullByte.Scripting.Tests;

public sealed class ScriptApiSurfaceTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task RunSourceAsync_PlayerServerNetworkAndFiles_BehavePerContract()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        await ScriptTestHelpers.ScanAsync(game, Cancellation);
        await ScriptTestHelpers.WriteFileAsync(game, TestSetup.HomeId, "scripts/seed.cs", "seed", Cancellation);
        await ScriptTestHelpers.WriteFileAsync(game, TestSetup.N00dlesId, "copyme.cx", "copied-data", Cancellation);
        var output = new List<string>();
        const string source = """
            nb.Print($"money:{nb.Player.Money}");
            var skills = await nb.Player.GetSkillsAsync();
            nb.Print($"hack:{skills.Hacking.Level}");
            nb.Print($"n00dles:{await nb.Server.GetServerMoneyAvailableAsync("n00dles")}");
            nb.Print($"maxram:{await nb.Server.GetServerMaxRamAsync("home")}");
            nb.Print($"sec:{await nb.Server.GetServerSecurityLevelAsync("n00dles")}");
            nb.Print($"minsec:{await nb.Server.GetServerMinSecurityLevelAsync("n00dles")}");
            nb.Print($"req:{await nb.Server.GetServerRequiredHackingLevelAsync("n00dles")}");
            nb.Print($"ports:{await nb.Server.GetServerNumPortsRequiredAsync("n00dles")}");
            nb.Print($"portlist:{(await nb.Server.GetServerPortsAsync("n00dles")).Count}");
            nb.Print($"used:{await nb.Server.GetServerUsedRamAsync("home")}");
            nb.Print($"root:{await nb.Server.HasRootAccessAsync("n00dles")}");
            nb.Print($"scan:{string.Join(",", await nb.Network.ScanAsync("home"))}");
            nb.Print($"listed:{(await nb.Files.ListAsync("home")).Contains("scripts/seed.cs")}");
            nb.Print($"read:{await nb.Files.ReadAsync("copyme.cx", "n00dles")}");
            nb.Print($"write:{await nb.Files.WriteAsync("deep/new.txt", "data", "home")}");
            nb.Print($"readback:{await nb.Files.ReadAsync("deep/new.txt")}");
            nb.Print($"move:{await nb.Files.MoveAsync("deep/new.txt", "moved/new.txt", "home")}");
            nb.Print($"delete:{await nb.Files.DeleteAsync("moved/new.txt", "home")}");
            nb.Print($"missing:{await nb.Files.ReadAsync("nope.txt") ?? "null"}");
            nb.Print($"invalidwrite:{await nb.Files.WriteAsync("bad\\path", "x", "home")}");
            nb.Print($"copy:{await nb.Files.CopyAsync("n00dles", "home", ["copyme.cx"])}");
            nb.Print($"copied:{await nb.Files.ReadAsync("copyme.cx")}");
            try { await nb.Server.GetServerMoneyAvailableAsync("missing"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Files.ListAsync("missing"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """;

        var result = await runtime.RunSourceAsync("source-files", source, output.Add, Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(
            [
                "money:0",
                "hack:1",
                "n00dles:25000",
                "maxram:8",
                "sec:3",
                "minsec:2",
                "req:1",
                "ports:0",
                "portlist:0",
                "used:0",
                "root:True",
                "scan:n00dles",
                "listed:True",
                "read:copied-data",
                "write:True",
                "readback:data",
                "move:True",
                "delete:True",
                "missing:null",
                "invalidwrite:False",
                "copy:True",
                "copied:copied-data",
                "server-not-found",
                "server-not-found"
            ],
            output);
        Assert.Equal("home", game.Current.Player.CurrentServer);
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task RunSourceAsync_Activities_StartsBackgroundActivitiesAndReportsStatus()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        await ScriptTestHelpers.EarnMoneyAsync(game, 100_000m, Cancellation);
        var output = new List<string>();
        const string source = """
            var work = await nb.Activities.WorkAsync("Pixelworks", "Software");
            nb.Print($"work:{work.Succeeded}");
            var status = await nb.Activities.GetStatusAsync();
            nb.Print($"status:{status?.Kind}:{status?.InBackground}");
            var job = await nb.Activities.GetJobAsync("pixelworks");
            nb.Print($"job:{job?.Title}:{job?.Rank}/{job?.Ranks}");
            nb.Print($"stop:{await nb.Activities.StopAsync()}:{await nb.Activities.StopAsync()}");
            var study = await nb.Activities.StudyAsync("Algorithms");
            nb.Print($"study:{study.Succeeded}");
            var studyStatus = await nb.Activities.GetStatusAsync();
            nb.Print($"studyStatus:{studyStatus?.Kind}:{studyStatus?.InBackground}");
            await nb.Activities.StopAsync();
            var train = await nb.Activities.TrainAsync("Strength");
            nb.Print($"train:{train.Succeeded}");
            await nb.Activities.StopAsync();
            nb.Print($"idle:{await nb.Activities.GetStatusAsync() is null}");
            nb.Print($"chance:{(await nb.Activities.GetCrimeChanceAsync("Shoplift")) > 0}");
            nb.Print($"rep:{(await nb.Activities.GetReputationAsync("pixelworks")) == 0}");
            nb.Print($"skill:{await nb.Activities.GetSkillLevelAsync("Hacking")}");
            nb.Print($"lists:{(await nb.Activities.GetCompaniesAsync()).Contains("pixelworks")}:{(await nb.Activities.GetCoursesAsync()).Contains("algorithms")}:{(await nb.Activities.GetCrimesAsync()).Contains("shoplift")}");
            try { await nb.Activities.GetSkillLevelAsync("luck"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """;

        var result = await runtime.RunSourceAsync("source-activities", source, output.Add, Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(
            [
                "work:True",
                "status:work:True",
                "job:Intern:1/1",
                "stop:True:False",
                "study:True",
                "studyStatus:study:True",
                "train:True",
                "idle:True",
                "chance:True",
                "rep:True",
                "skill:1",
                "lists:True:True:True",
                "unknown-skill"
            ],
            output);
    }

    [Fact]
    public async Task RunSourceAsync_CrimeAsync_CompletesOneAttemptThroughGameTime()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        var output = new List<string>();
        const string source = """
            var outcome = await nb.Activities.CrimeAsync("Shoplift");
            nb.Print($"started:{outcome.Started}");
            nb.Print($"completed:{outcome.Completed}");
            nb.Print($"succeeded:{outcome.Succeeded}");
            nb.Print($"money:{outcome.Money > 0}");
            nb.Print($"xp:{outcome.Experience.TryGetValue("hacking", out var value) && value > 0}");
            nb.Print($"message:{outcome.Message}");
            """;

        var run = runtime.RunSourceAsync("source-crime", source, output.Add, Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => game.Current.Activity is not null,
            Cancellation,
            "crime activity start");
        Assert.Equal(ActivityMode.Background, game.Current.Activity!.Mode);
        await ScriptTestHelpers.AdvanceAsync(game, time, TimeSpan.FromMilliseconds(200), Cancellation);
        var result = await run.WaitAsync(ScriptTestHelpers.WaitTimeout, Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(
            [
                "started:True",
                "completed:True",
                "succeeded:True",
                "money:True",
                "xp:True",
                "message:The attempt succeeded."
            ],
            output);
        Assert.Null(game.Current.Activity);

        var blockedOutput = new List<string>();
        Assert.True((await game.SendAsync(
            new StartCrimeCommand("shoplift", ActivityMode.Background, Repeat: true),
            Actor.Terminal,
            Cancellation)).IsSuccess);
        var blocked = await runtime.RunSourceAsync(
            "source-crime-blocked",
            """
            var outcome = await nb.Activities.CrimeAsync("Shoplift");
            nb.Print($"started:{outcome.Started}:{outcome.Code}:{outcome.Completed}");
            """,
            blockedOutput.Add,
            Cancellation);
        Assert.True(blocked.Succeeded, blocked.Error);
        Assert.Equal(["started:False:activity-already-running:False"], blockedOutput);
    }

    [Fact]
    public async Task RunSourceAsync_FactionsAndAugmentations_AreReadOnlyReports()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        Assert.True((await game.SendAsync(new JoinFactionCommand("test-lab"), Actor.Terminal, Cancellation)).IsSuccess);
        var output = new List<string>();
        const string source = """
            nb.Print($"factions:{(await nb.Factions.GetFactionsAsync()).Contains("test-lab")}");
            nb.Print($"joined:{(await nb.Factions.GetJoinedAsync()).Contains("test-lab")}");
            nb.Print($"invites:{(await nb.Factions.GetInvitationsAsync()).Contains("bright-wardens")}");
            var info = await nb.Factions.GetInfoAsync("Test Lab");
            nb.Print($"factionInfo:{info is not null && info.Joined && !info.Invited && info.Work.Contains("Hacking")}");
            nb.Print($"rep:{(await nb.Factions.GetReputationAsync("test-lab")) == 0}");
            nb.Print($"favor:{(await nb.Factions.GetFavorAsync("test-lab")) == 0}");
            nb.Print($"unknownInfo:{await nb.Factions.GetInfoAsync("missing") is null}");
            try { await nb.Factions.GetFavorAsync("missing"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            nb.Print($"augs:{(await nb.Augmentations.GetAugmentationsAsync()).Contains("synaptic-bridge")}");
            nb.Print($"installed:{(await nb.Augmentations.GetInstalledAsync()).Count == 0}");
            nb.Print($"queued:{(await nb.Augmentations.GetQueuedAsync()).Count == 0}");
            nb.Print($"offered:{(await nb.Augmentations.GetOfferedAsync("Test Lab")).Contains("synaptic-bridge")}");
            var augmentation = await nb.Augmentations.GetInfoAsync("Synaptic Bridge");
            nb.Print($"augInfo:{augmentation is not null && augmentation.Id == "synaptic-bridge" && augmentation.Effects["hackingSkill"] == 1.1 && !augmentation.Repeatable && augmentation.Factions.Contains("test-lab")}");
            nb.Print($"price:{await nb.Augmentations.GetPriceAsync("synaptic-bridge") == 1000m}");
            nb.Print($"req:{await nb.Augmentations.GetReputationRequirementAsync("synaptic-bridge") == 0}");
            nb.Print($"count:{await nb.Augmentations.GetInstallCountAsync()}");
            nb.Print($"unknownAug:{await nb.Augmentations.GetInfoAsync("missing") is null}");
            try { await nb.Augmentations.GetPriceAsync("missing"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """;

        var result = await runtime.RunSourceAsync("source-factions", source, output.Add, Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(
            [
                "factions:True",
                "joined:True",
                "invites:True",
                "factionInfo:True",
                "rep:True",
                "favor:True",
                "unknownInfo:True",
                "unknown-faction",
                "augs:True",
                "installed:True",
                "queued:True",
                "offered:True",
                "augInfo:True",
                "price:True",
                "req:True",
                "count:0",
                "unknownAug:True",
                "unknown-augmentation"
            ],
            output);
    }

    [Fact]
    public async Task RunSourceAsync_BotnetAndCloud_PurchaseUpgradeAndReportFailures()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        var noMoneyOutput = new List<string>();
        var noMoney = await runtime.RunSourceAsync(
            "source-botnet-broke",
            """
            var failed = await nb.Botnet.PurchaseNodeAsync();
            nb.Print($"{failed.Succeeded}:{failed.Code}");
            """,
            noMoneyOutput.Add,
            Cancellation);
        Assert.True(noMoney.Succeeded, noMoney.Error);
        Assert.Equal(["False:insufficient-funds"], noMoneyOutput);

        await ScriptTestHelpers.EarnMoneyAsync(game, 1_000_000m, Cancellation);
        var output = new List<string>();
        const string source = """
            nb.Print($"nodes0:{await nb.Botnet.NumberOfNodesAsync()}");
            var bought = await nb.Botnet.PurchaseNodeAsync();
            nb.Print($"bought:{bought.Succeeded}:{bought.NodeIndex}:{bought.Cost}");
            nb.Print($"nodes1:{await nb.Botnet.NumberOfNodesAsync()}");
            nb.Print($"next:{(await nb.Botnet.GetNextNodeCostAsync()).HasValue}");
            var stats = await nb.Botnet.GetNodeStatsAsync(0);
            nb.Print($"stats:{stats.Level}:{stats.Ram}:{stats.Cores}");
            var costs = (await nb.Botnet.GetLevelUpgradeCostAsync(0)).HasValue &&
                (await nb.Botnet.GetRamUpgradeCostAsync(0)).HasValue &&
                (await nb.Botnet.GetCoreUpgradeCostAsync(0)).HasValue;
            nb.Print($"costs:{costs}");
            nb.Print($"uplevel:{(await nb.Botnet.UpgradeLevelAsync(0)).Succeeded}");
            nb.Print($"upram:{(await nb.Botnet.UpgradeRamAsync(0)).Succeeded}");
            nb.Print($"upcore:{(await nb.Botnet.UpgradeCoreAsync(0)).Succeeded}");
            var stats2 = await nb.Botnet.GetNodeStatsAsync(0);
            nb.Print($"stats2:{stats2.Level}:{stats2.Ram}:{stats2.Cores}");
            try { await nb.Botnet.GetNodeStatsAsync(99); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            nb.Print($"missingCosts:{await nb.Botnet.GetLevelUpgradeCostAsync(99) is null && await nb.Botnet.GetRamUpgradeCostAsync(99) is null && await nb.Botnet.GetCoreUpgradeCostAsync(99) is null}");
            nb.Print($"cloudCost:{(await nb.Cloud.GetServerCostAsync(8)).HasValue}");
            var purchased = await nb.Cloud.PurchaseAsync("mycloud", 8);
            nb.Print($"purchased:{purchased.Succeeded}:{purchased.Server?.Hostname}:{purchased.Cost > 0}");
            nb.Print($"servers:{(await nb.Cloud.GetServersAsync()).Count}");
            var upgraded = await nb.Cloud.UpgradeAsync("mycloud");
            nb.Print($"upgraded:{upgraded.Succeeded}:{upgraded.Server?.MaximumRam}:{upgraded.Server?.UsedRam}");
            var renamed = await nb.Cloud.RenameAsync("mycloud", "renamed");
            nb.Print($"renamed:{renamed.Succeeded}:{renamed.Server?.Hostname}");
            nb.Print($"found:{await nb.Cloud.GetServerAsync("RENAMED") is not null}:{await nb.Cloud.GetServerAsync("mycloud") is null}");
            nb.Print($"upgradeCost:{(await nb.Cloud.GetUpgradeCostAsync("renamed")).HasValue}");
            var badTier = await nb.Cloud.PurchaseAsync("badcloud", 7);
            nb.Print($"badTier:{badTier.Succeeded}:{badTier.Code}");
            nb.Print($"dup:{(await nb.Cloud.PurchaseAsync("renamed", 8)).Code}");
            try { await nb.Cloud.GetServerCostAsync(7); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Cloud.GetUpgradeCostAsync(""); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """;

        var result = await runtime.RunSourceAsync("source-botnet-cloud", source, output.Add, Cancellation);

        Assert.True(result.Succeeded, result.Error);
        Assert.Equal(
            [
                "nodes0:0",
                "bought:True:0:1000",
                "nodes1:1",
                "next:True",
                "stats:1:1:1",
                "costs:True",
                "uplevel:True",
                "upram:True",
                "upcore:True",
                "stats2:2:2:2",
                "index-out-of-range",
                "missingCosts:True",
                "cloudCost:True",
                "purchased:True:mycloud:True",
                "servers:1",
                "upgraded:True:16:0",
                "renamed:True:renamed",
                "found:True:True",
                "upgradeCost:True",
                "badTier:False:invalid-ram-tier",
                "dup:cloud-hostname-duplicate",
                "invalid-ram-tier",
                "invalid-argument"
            ],
            output);
    }

    [Fact]
    public async Task RunSourceAsync_Storage_IsThrowawayAndNormalized()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        var startedEvents = new List<ScriptStarted>();
        using var subscription = game.Events.OfType<ScriptStarted>().Subscribe(startedEvents.Add);
        var output = new List<string>();
        const string source = """
            var seen = nb.Storage.TryGetValue("runs", out var stored) ? (long)stored + 1 : 1L;
            nb.Storage["runs"] = seen;
            nb.Print($"runs:{seen}");
            try { nb.Storage["bad"] = double.NaN; }
            catch (ScriptApiException exception) { nb.Print($"nan:{exception.Code}"); }
            var loop = new List<object?>();
            loop.Add(loop);
            try { nb.Storage["cycle"] = loop; }
            catch (ScriptApiException exception) { nb.Print($"cycle:{exception.Code}"); }
            try { nb.Storage[""] = 1; }
            catch (ScriptApiException exception) { nb.Print($"key:{exception.Code}"); }
            """;

        var first = await runtime.RunSourceAsync(
            "source-storage",
            source,
            output.Add,
            Cancellation,
            hostname: "home",
            filename: "storage.cs");
        var second = await runtime.RunSourceAsync(
            "source-storage-2",
            source,
            output.Add,
            Cancellation,
            hostname: "home",
            filename: "storage.cs");

        Assert.True(first.Succeeded, first.Error);
        Assert.True(second.Succeeded, second.Error);
        Assert.Equal(
            [
                "runs:1",
                "nan:invalid-storage-value",
                "cycle:invalid-storage-value",
                "key:invalid-storage-key",
                "runs:1",
                "nan:invalid-storage-value",
                "cycle:invalid-storage-value",
                "key:invalid-storage-key"
            ],
            output);
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        await ScriptTestHelpers.WaitUntilAsync(
            () => startedEvents.Count == 2,
            Cancellation,
            "ephemeral ScriptStarted events");
        Assert.All(startedEvents, gameEvent =>
        {
            Assert.Equal(0, gameEvent.ProcessId);
            Assert.Equal("home", gameEvent.Hostname);
            Assert.Equal("storage.cs", gameEvent.Filename);
            Assert.Equal(1, gameEvent.Threads);
            Assert.Equal(0d, gameEvent.RamCost);
        });
    }
}
