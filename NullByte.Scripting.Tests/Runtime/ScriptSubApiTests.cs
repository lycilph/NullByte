using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;
using NullByte.Domain.Simulation;
using NullByte.ScriptApi;
using NullByte.Scripting.Adapters;
using NullByte.Scripting.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests.Runtime;

public sealed class ScriptSubApiTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task RunAsync_PlayerAndActivitiesSubApis_ReportsMoneyAndSkills()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print(nb.Player.Money.ToString());
            nb.Print((await nb.Activities.GetSkillLevelAsync("hacking")) >= 1 ? "level-ok" : "level-bad");
            nb.Print((await nb.Player.GetSkillsAsync()).Hacking.Level >= 1 ? "skills-ok" : "skills-bad");
            try { await nb.Activities.GetSkillLevelAsync("luck"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["1000000", "level-ok", "skills-ok", "unknown-skill"], output);
    }

    [Fact]
    public async Task RunAsync_QueryWithoutAvailableCapability_FailsClosed()
    {
        await using var game = CreateGame(new ManualTimeProvider(), ProgressionMode.Tutorial);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("await nb.Botnet.NumberOfNodesAsync();", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_PlayerMoneyWithoutCapability_FailsClosed()
    {
        await using var game = CreateGame(new ManualTimeProvider(), ProgressionMode.Tutorial);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("nb.Print(nb.Player.Money.ToString());", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_CloudServerInfoWithoutScriptInspectionCapability_HidesUsedRam()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            includeScriptInspectionCapability: false,
            grantedCapabilities: ["cloud.inspect", "cloud.purchase"]);
        var purchase = await game.SubmitAsync(
            new PurchaseCloudServerCommand("cloud-test", 8),
            new Actor(ActorKind.Ui, string.Empty),
            TestContext.Current.CancellationToken);
        Assert.Equal(CommandResultStatus.Succeeded, purchase.Status);

        var launcher = new FixedRamScriptLauncher(usedRam: 12.5);
        var adapter = new ScriptApiAdapter(
            game,
            game as IGameQueries,
            new Actor(ActorKind.Script, "test-script"),
            TestContext.Current.CancellationToken,
            _ => { },
            launcher: launcher);

        var servers = await adapter.Cloud.GetServersAsync();

        Assert.Equal(0, Assert.Single(servers).UsedRam);
        Assert.Equal(0, launcher.UsedRamCalls);
    }

    [Fact]
    public async Task RunAsync_SubApiReadsWithoutCapabilities_FailClosed()
    {
        await using var game = CreateGame(new ManualTimeProvider(), ProgressionMode.Tutorial);
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            try { await nb.Player.GetSkillsAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Files.ListAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Botnet.NumberOfNodesAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Cloud.GetServersAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Activities.GetStatusAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Factions.GetFactionsAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            try { await nb.Augmentations.GetInstalledAsync(); } catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(Enumerable.Repeat("capability-not-available", 7), output);
    }

    [Fact]
    public async Task RunAsync_ScanWithoutNetworkScanCapability_FailsEvenWhenNoNeighborsAreKnown()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            grantedCapabilities: ["network.inspect"],
            discoverOtherServer: false);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("await nb.Network.ScanAsync();", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_ConnectWithoutNetworkConnectCapability_IsRejected()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            grantedCapabilities: ["network.inspect", "network.scan"]);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("await nb.Network.ConnectAsync(\"other\");", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_ActivityConfigurationReadsRequireTheirSpecificCapability()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            grantedCapabilities: ["activities.manage"]);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("await nb.Activities.GetCompaniesAsync();", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_SubApiMutationsWithoutCapabilities_AreRejectedByActorPolicy()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            grantedCapabilities: ["botnet.inspect", "cloud.inspect"]);
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            var botnet = await nb.Botnet.PurchaseNodeAsync();
            nb.Print(botnet.Code);
            var cloud = await nb.Cloud.PurchaseAsync("locked-cloud");
            nb.Print(cloud.Code);
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(
            ["capability-not-available", "capability-not-available"],
            output);
    }

    [Fact]
    public async Task RunAsync_FileMutationWithoutCapability_IsRejectedByActorPolicy()
    {
        await using var game = CreateGame(
            new ManualTimeProvider(),
            ProgressionMode.Tutorial,
            grantedCapabilities: ["network.inspect"]);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync(
                "await nb.Files.WriteAsync(\"denied.txt\", \"data\");",
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_DirectProcessControlWithoutCapability_FailsClosed()
    {
        await using var game = CreateGame(new ManualTimeProvider(), ProgressionMode.Tutorial);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(() =>
            host.RunAsync("nb.Process.Kill(1);", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("capability-not-available", exception.Code);
    }

    [Fact]
    public async Task RunAsync_FilesSubApi_ListsReadsWritesMovesDeletesAndCopies()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print((await nb.Files.ListAsync()).Contains("tools/a.cx") ? "listed" : "not-listed");
            nb.Print(await nb.Files.ReadAsync("tools/a.cx"));
            nb.Print(await nb.Files.WriteAsync("new.cx", "data") ? "wrote" : "no-write");
            nb.Print(await nb.Files.ReadAsync("new.cx"));
            nb.Print(await nb.Files.MoveAsync("new.cx", "moved.cx") ? "moved" : "no-move");
            nb.Print(await nb.Files.DeleteAsync("moved.cx") ? "deleted" : "no-delete");
            nb.Print(await nb.Files.ReadAsync("missing.cx") ?? "null-read");
            nb.Print(await nb.Files.CopyAsync("other", "foodnstuff", ["copyme.cx"]) ? "copied" : "no-copy");
            nb.Print(await nb.Files.ReadAsync("copyme.cx"));
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(
            ["listed", "file-body", "wrote", "data", "moved", "deleted", "null-read", "copied", "copied-data"],
            output);
    }

    [Fact]
    public async Task RunAsync_BotnetSubApi_PurchasesUpgradesAndInspects()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print((await nb.Botnet.NumberOfNodesAsync()).ToString());
            var purchase = await nb.Botnet.PurchaseNodeAsync();
            nb.Print(purchase.Succeeded ? "purchased" : "no-purchase");
            nb.Print((await nb.Botnet.NumberOfNodesAsync()).ToString());
            nb.Print((await nb.Botnet.GetNextNodeCostAsync()).HasValue ? "cost-ok" : "cost-null");
            nb.Print((await nb.Botnet.GetNodeStatsAsync(0)).Level.ToString());
            nb.Print((await nb.Botnet.UpgradeRamAsync(0)).Succeeded ? "upgraded" : "no-upgrade");
            try { await nb.Botnet.GetNodeStatsAsync(99); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["1", "purchased", "2", "cost-ok", "1", "upgraded", "index-out-of-range"], output);
    }

    [Fact]
    public async Task RunAsync_CloudSubApi_PurchasesUpgradesAndRenames()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print((await nb.Cloud.GetServerCostAsync(8)).HasValue ? "cost-ok" : "cost-null");
            var bought = await nb.Cloud.PurchaseAsync("mycloud", 8);
            nb.Print(bought.Succeeded ? bought.Server!.Hostname : "no-purchase");
            nb.Print((await nb.Cloud.GetServersAsync()).Count.ToString());
            var upgraded = await nb.Cloud.UpgradeAsync("mycloud");
            nb.Print(upgraded.Succeeded && upgraded.Server!.MaximumRam == 16 ? "upgraded" : "no-upgrade");
            var renamed = await nb.Cloud.RenameAsync("mycloud", "renamed");
            nb.Print(renamed.Succeeded && renamed.Server!.Hostname == "renamed" ? "renamed" : "no-rename");
            nb.Print((await nb.Cloud.GetServerAsync("renamed")) is not null ? "found" : "missing");
            try { await nb.Cloud.GetServerCostAsync(7); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(
            ["cost-ok", "mycloud", "1", "upgraded", "renamed", "found", "invalid-ram-tier"],
            output);
    }

    [Fact]
    public async Task RunAsync_ActivitiesSubApi_StartsStopsAndReports()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            var work = await nb.Activities.WorkAsync("pixelworks", "Software");
            nb.Print(work.Succeeded ? "work-ok" : $"work-fail:{work.Message}");
            var status = await nb.Activities.GetStatusAsync();
            nb.Print(status?.Kind ?? "none");
            nb.Print((await nb.Activities.GetJobAsync("pixelworks"))?.Rank.ToString() ?? "no-job");
            nb.Print(await nb.Activities.StopAsync() ? "stopped" : "no-stop");
            nb.Print(await nb.Activities.StopAsync() ? "stopped-again" : "no-stop-again");
            var study = await nb.Activities.StudyAsync("algorithms");
            nb.Print(study.Succeeded ? "study-ok" : $"study-fail:{study.Message}");
            await nb.Activities.StopAsync();
            var train = await nb.Activities.TrainAsync("strength");
            nb.Print(train.Succeeded ? "train-ok" : $"train-fail:{train.Message}");
            await nb.Activities.StopAsync();
            nb.Print((await nb.Activities.GetCompaniesAsync()).Contains("pixelworks") ? "companies" : "no-companies");
            nb.Print((await nb.Activities.GetCoursesAsync()).Contains("algorithms") ? "courses" : "no-courses");
            nb.Print((await nb.Activities.GetCrimesAsync()).Contains("shoplift") ? "crimes" : "no-crimes");
            nb.Print(await nb.Activities.GetCrimeChanceAsync("shoplift") >= 0 ? "chance-ok" : "chance-bad");
            nb.Print((await nb.Activities.GetReputationAsync("pixelworks")).ToString());
            nb.Print((await nb.Activities.GetSkillLevelAsync("hacking")) >= 1 ? "skill-ok" : "skill-bad");
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(
            ["work-ok", "work", "1", "stopped", "no-stop-again", "study-ok", "train-ok",
             "companies", "courses", "crimes", "chance-ok", "0", "skill-ok"],
            output);
    }

    [Fact]
    public async Task RunAsync_CrimeAsync_CompletesAfterGameTimeAndReportsOutcome()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(
            timeProvider,
            ProgressionMode.Tutorial,
            grantedCapabilities: ["activities.crime"]);
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        var execution = host.RunAsync("""
            var outcome = await nb.Activities.CrimeAsync("shoplift");
            nb.Print(outcome.Started ? "started" : "not-started");
            nb.Print(outcome.Completed ? "completed" : "not-completed");
            """, output.Add, TestContext.Current.CancellationToken);

        for (var attempt = 0; attempt < 200 && !execution.IsCompleted; attempt++)
        {
            timeProvider.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await execution.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.Equal(["started", "completed"], output);
    }

    [Fact]
    public async Task RunAsync_FactionsAndAugmentationsSubApis_AreReadOnlyReports()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print((await nb.Factions.GetFactionsAsync()).Contains("ghostline") ? "listed" : "missing");
            nb.Print((await nb.Factions.GetJoinedAsync()).Contains("ghostline") ? "joined" : "not-joined");
            nb.Print((await nb.Factions.GetInvitationsAsync()).Contains("bright-wardens") ? "invited" : "not-invited");
            var info = await nb.Factions.GetInfoAsync("ghostline");
            nb.Print(info is not null && info.Joined ? "info-ok" : "info-bad");
            nb.Print((await nb.Factions.GetReputationAsync("ghostline")).ToString());
            nb.Print((await nb.Factions.GetFavorAsync("ghostline")).ToString());
            nb.Print((await nb.Augmentations.GetInstalledAsync()).Contains("synaptic-bridge") ? "installed" : "not-installed");
            nb.Print((await nb.Augmentations.GetInstallCountAsync()).ToString());
            nb.Print((await nb.Augmentations.GetOfferedAsync("ghostline")).Contains("synaptic-bridge") ? "offered" : "not-offered");
            nb.Print((await nb.Augmentations.GetInfoAsync("synaptic-bridge"))?.Repeatable == false ? "info-ok" : "info-bad");
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(
            ["listed", "joined", "invited", "info-ok", "42", "3", "installed", "1", "offered", "info-ok"],
            output);
    }

    private static IGame CreateGame(
        TimeProvider timeProvider,
        ProgressionMode progressionMode = ProgressionMode.Freeplay,
        bool includeScriptInspectionCapability = true,
        IEnumerable<string>? grantedCapabilities = null,
        bool discoverOtherServer = true)
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var foodnstuff = new Server(
            new ServerId(Guid.NewGuid()), "foodnstuff", 100, 10_000, 1, 1, 8, true,
            growthParameter: 50, ports: [ServerPort.Ssh], requiredPorts: 1);
        var other = new Server(
            new ServerId(Guid.NewGuid()), "other", 500, 1_000, 1, 10, 8, true,
            ports: [ServerPort.Ssh], requiredPorts: 1);
        network.AddServer(home);
        network.AddServer(foodnstuff);
        network.AddServer(other);
        network.Connect(home.Id, foodnstuff.Id);
        network.Connect(foodnstuff.Id, other.Id);

        var player = new Player(1_000_000, foodnstuff.Id);
        if (discoverOtherServer)
            player.DiscoverServer(other.Id);
        player.AddProgram("nuke");
        player.AddProgram("brutessh");
        var granted = grantedCapabilities is null
            ? ImmutableArray<string>.Empty
            : grantedCapabilities.ToImmutableArray();
        var state = new GameState(
            player, network, DateTimeOffset.UtcNow,
            progression: new GameProgressionState(
                progressionMode,
                completedMilestoneIds: granted.IsEmpty ? [] : ["test.capabilities"]));
        state.FileSystem.WriteFile(foodnstuff.Id, "tools/a.cx", "file-body");
        state.FileSystem.WriteFile(other.Id, "copyme.cx", "copied-data");
        state.Botnet.AddNode();

        state.Factions.Invite("ghostline");
        state.Factions.Join("ghostline");
        state.Factions.Invite("bright-wardens");
        state.Factions.AddReputation("ghostline", 42);
        state.Factions.AddFavor("ghostline", 3);
        state.Augmentations.RestoreInstalled([new KeyValuePair<string, int>("synaptic-bridge", 1)], installCount: 1);

        var activityCatalog = CreateActivityCatalog();
        var factionCatalog = new FactionCatalog(
        [
            new Faction("ghostline", "Ghostline", "Shadow hackers.", new FactionRequirements(),
                ["bright-wardens"], [FactionWorkKind.Hacking]),
            new Faction("bright-wardens", "Bright Wardens", "Corporate wardens.", new FactionRequirements(),
                [], [FactionWorkKind.Field]),
        ]);
        var augmentationCatalog = new AugmentationCatalog(
        [
            new Augmentation("synaptic-bridge", "Synaptic Bridge", "Think faster.",
                ["ghostline"], 1_000m, 10, [],
                new Dictionary<AugmentationEffectKind, double> { [AugmentationEffectKind.HackingSkill] = 1.1 }),
        ]);

        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 0.1,
            HackDifficultyFactor = 0,
            HackDifficultyBase = 1,
            HackSkillBase = 0
        };
        var modifiers = AugmentationModifiers.Calculate(augmentationCatalog, state.Augmentations);
        var skills = new SkillFormulas(balance, modifiers);
        var formulas = new ServerOperationFormulas(balance, skills, modifiers);
        var mechanics = new ServerActionMechanics(formulas, new FixedRandomSource().NextDouble);
        var activityFormulas = new ActivityFormulas(balance, skills, modifiers);
        var botnetFormulas = new BotnetFormulas(balance, modifiers);
        var cloudFormulas = new CloudServerFormulas(balance);

        var handlers = new CommandHandlerRegistry();
        handlers.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, mechanics));
        handlers.Register<GrowCommand, GrowResult>(new GrowCommandHandler(formulas, mechanics));
        handlers.Register<WeakenCommand, WeakenResult>(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register<BackdoorCommand, BackdoorResult>(new BackdoorCommandHandler(formulas, mechanics));
        handlers.Register<SleepCommand, bool>(new SleepCommandHandler());
        var progressionCatalog = new GameplayProgressionCatalog(
            new[]
            {
                "action.nuke", "port.ssh", "network.inspect", "network.scan", "network.connect", "player.profile",
                "files.navigation", "files.read", "files.manage",
                "botnet.inspect", "botnet.purchase", "botnet.upgrade",
                "cloud.inspect", "cloud.purchase", "cloud.manage",
                "activities.manage", "activities.learn", "activities.work", "activities.crime",
                "factions.inspect", "augmentations.inspect",
                "scripts.execute", "scripts.control"
            }.Concat(includeScriptInspectionCapability ? ["scripts.inspect"] : [])
                .Select(id => new ProgressionCapability(id, id, id, false, null)).ToImmutableArray(),
            [],
            granted.IsEmpty
                ? []
                : [new ProgressionMilestone(
                    "test.capabilities", "Test capabilities", "Test capability grants.",
                    "test.capabilities", ImmutableArray<NullByte.Core.Conditions.FactPayloadFilter>.Empty, granted)]);
        var programCatalog = new ProgramCatalog(
        [
            new("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"]),
            new("brutessh", "BruteSSH", "Open SSH.", 1_000m, ["port.ssh"])
        ], progressionCatalog);
        var capabilityAvailability = new CapabilityAvailability(programCatalog);
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills, programCatalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(programCatalog));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());
        handlers.Register<NullByte.Core.Files.ServerFileCommand, NullByte.Core.Files.ServerFileResult>(
            new NullByte.Core.Files.ServerFileCommandHandler());
        handlers.Register<PurchaseBotnetNodeCommand, BotnetPurchaseResult>(new PurchaseBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register<UpgradeBotnetNodeCommand, BotnetPurchaseResult>(new UpgradeBotnetNodeCommandHandler(botnetFormulas));
        handlers.Register<PurchaseCloudServerCommand, CloudServerResult>(new PurchaseCloudServerCommandHandler(cloudFormulas));
        handlers.Register<UpgradeCloudServerCommand, CloudServerResult>(new UpgradeCloudServerCommandHandler(cloudFormulas));
        handlers.Register<RenameCloudServerCommand, CloudServerResult>(new RenameCloudServerCommandHandler());
        handlers.Register<StartActivityCommand, string>(new StartActivityCommandHandler(activityCatalog, skills, activityFormulas));
        handlers.Register<StopActivityCommand, string>(new StopActivityCommandHandler());
        handlers.Register<SetActivityModeCommand, string>(new SetActivityModeCommandHandler());

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());
        queries.Register(new GetServerDetailsByHostnameQueryHandler());
        queries.Register(new GetBotnetConfigurationQueryHandler(balance));
        queries.Register(new GetBotnetStateQueryHandler(botnetFormulas));
        queries.Register(new GetCloudServersQueryHandler(cloudFormulas));
        queries.Register(new GetActivityConfigurationQueryHandler(activityCatalog, activityFormulas, skills));
        queries.Register(new GetActivityStateQueryHandler(activityCatalog));
        queries.Register(new GetSkillProgressQueryHandler(skills));
        queries.Register(new GetFactionStateQueryHandler(factionCatalog));
        queries.Register(new GetAugmentationStateQueryHandler(augmentationCatalog, balance));

        return new Game(
            state,
            handlers,
            new CapabilityActorPolicy(ScriptRestrictedActorPolicy.Instance, capabilityAvailability),
            options: new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider),
            simulation: new GameSimulation(botnetFormulas, balance, new FixedRandomSource().NextDouble, activityCatalog, modifiers),
            queryHandlers: queries,
            activityCatalog: activityCatalog,
            progressionCatalog: progressionCatalog,
            capabilityAvailability: capabilityAvailability);
    }

    private static ActivityCatalog CreateActivityCatalog()
    {
        ImmutableDictionary<SkillKind, double> Xp(SkillKind kind, double amount) =>
            ImmutableDictionary<SkillKind, double>.Empty.Add(kind, amount);

        return new ActivityCatalog(
            courses:
            [
                new Course("algorithms", ActivityKind.Study, 10m, Xp(SkillKind.Hacking, 2)),
                new Course("strength", ActivityKind.Training, 10m, Xp(SkillKind.Strength, 1)),
            ],
            facilities:
            [
                new Facility("rothman-university", ActivityKind.Study, 1, 1m),
                new Facility("iron-gym", ActivityKind.Training, 1, 1m),
            ],
            companies:
            [
                new Company("pixelworks",
                [
                    new Career("software",
                    [
                        new JobRank("Intern", 10, 1, 0,
                            ImmutableDictionary<SkillKind, int>.Empty,
                            Xp(SkillKind.Hacking, 1),
                            ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1)),
                    ]),
                ]),
            ],
            crimes:
            [
                new Crime("shoplift", 1, 500m, 1, Xp(SkillKind.Hacking, 1),
                    ImmutableDictionary<SkillKind, double>.Empty.Add(SkillKind.Hacking, 1)),
            ]);
    }

    private sealed class FixedRamScriptLauncher(double usedRam) : IScriptLauncher
    {
        public int UsedRamCalls { get; private set; }

        public event Action<NullByte.Core.Scripting.ScriptProcessInfo>? ProcessStarted
        {
            add { }
            remove { }
        }

        public event Action<NullByte.Core.Scripting.ScriptProcessInfo>? ProcessCompleted
        {
            add { }
            remove { }
        }

        public event Action<NullByte.Core.Scripting.ScriptProcessInfo, Exception>? ProcessFailed
        {
            add { }
            remove { }
        }

        public event Action<NullByte.Core.Scripting.ScriptProcessInfo>? ProcessKilled
        {
            add { }
            remove { }
        }

        public event Action<NullByte.Core.Scripting.ScriptProcessInfo>? ProcessTerminated
        {
            add { }
            remove { }
        }

        public event Action<int, string>? ProcessOutput
        {
            add { }
            remove { }
        }

        public Task<ScriptStartResult> StartAsync(
            string hostname, string filename, IReadOnlyList<string> args, int threads,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<ScriptRamResult> MeasureRamAsync(
            string hostname, string filename, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IReadOnlyList<NullByte.Core.Scripting.ScriptProcessInfo> ProcessesRunning(string hostname) => [];

        public bool Kill(int pid) => false;

        public int KillAll() => 0;

        public bool ScriptRunning(string filename, string hostname) => false;

        public Task<double> GetScriptRamAsync(
            string filename, string hostname, CancellationToken cancellationToken = default) =>
            Task.FromResult(0d);

        public double GetUsedRam(string hostname) => usedRam;

        public double GetUsedRam(Guid serverId)
        {
            UsedRamCalls++;
            return usedRam;
        }
    }

    private sealed class FixedRandomSource : IRandomSource
    {
        public double NextDouble() => 0;
    }
}
