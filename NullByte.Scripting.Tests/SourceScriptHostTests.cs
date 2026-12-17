using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Networking;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.ScriptApi;
using NullByte.Scripting.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests;

public sealed class SourceScriptHostTests
{
    private static readonly TimeSpan HackDuration = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task RunAsync_StorageScript_EachRunStartsWithEmptyStorage()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();
        const string source = """
            var runs = nb.Storage.TryGetValue("runs", out var stored) ? (long)stored + 1 : 1L;
            nb.Storage["runs"] = runs;
            nb.Print($"runs {runs}");
            """;

        await host.RunAsync(source, output.Add, TestContext.Current.CancellationToken);
        await host.RunAsync(source, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["runs 1", "runs 1"], output);
    }

    [Fact]
    public async Task RunAsync_Arguments_AreAvailableThroughNbArgsAndDefaultToEmpty()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print(nb.Args.Count);
            nb.Print(string.Join("|", nb.Args));
            try { ((IList<string>)nb.Args)[0] = "changed"; }
            catch (NotSupportedException) { nb.Print("read-only"); }
            """, output.Add, TestContext.Current.CancellationToken, ["one", "two words"]);
        await host.RunAsync("nb.Print(nb.Args.Count);", output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["2", "one|two words", "read-only", "0"], output);
    }

    [Fact]
    public async Task RunAsync_ValidScript_ExecutesAndPublishesOutput()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print("before");
            nb.Print("after");
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["before", "after"], output);
    }

    [Fact]
    public async Task RunAsync_AfterSessionReplacement_UsesReplacementGame()
    {
        var original = CreateGame(TimeProvider.System);
        var replacement = CreateGame(TimeProvider.System);
        await using var session = new GameSession(original);
        var host = new SourceScriptHost(session);

        await session.ReplaceAsync(replacement);
        await host.RunAsync(
            "await nb.Server.HackAsync();",
            _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(replacement.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_UsingDirectiveAndTypeDeclaration_CompilesAndExecutes()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            using System.Text;
            nb.Print(ShowcaseMessage.Create());
            public static class ShowcaseMessage
            {
                public static string Create() => new StringBuilder("compiled").ToString();
            }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["compiled"], output);
    }

    [Fact]
    public async Task RunAsync_InvalidScript_ReportsCompilerDiagnostics()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptCompilationException>(
            () => host.RunAsync("this is not valid C#;", _ => { }, TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Diagnostics);
    }

    [Fact]
    public async Task RunAsync_RuntimeFailure_PropagatesScriptException()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.RunAsync(
                "throw new InvalidOperationException(\"script failed\");",
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.Equal("script failed", exception.Message);
    }

    [Fact]
    public async Task RunAsync_CoreReference_IsNotAvailableToPlayerScript()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptCompilationException>(
            () => host.RunAsync(
                "nb.Print(typeof(NullByte.Core.GameRuntime.IGame).Name);",
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Diagnostics);
    }

    [Fact]
    public async Task RunAsync_AwaitedHack_PrintsOnlyAfterHackCompletes()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var output = new SynchronizedOutput();

        var execution = host.RunAsync("""
            nb.Print("starting");
            var result = await nb.Server.HackAsync();
            nb.Print(result.Succeeded ? "hack complete" : "hack failed");
            """, output.Add, TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 1);
        Assert.Equal(["starting"], output.Snapshot());

        timeProvider.Advance(HackDuration);
        await execution.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(["starting", "hack complete"], output.Snapshot());
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_CanceledScript_CancelsItsPendingHack()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var execution = host.RunAsync(
            """
            await nb.Server.HackAsync();
            nb.Print("should not be printed");
            """,
            _ => { },
            cancellation.Token);

        await WaitForOperationCountAsync(game, 1);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        Assert.Equal(0m, game.Current.PlayerMoney);
        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task RunAsync_ScriptEndsWithUnawaitedHack_CancelsTheOrphanedOperation()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var operationsWhenScriptEnded = -1;

        await host.RunAsync(
            """
            _ = nb.Server.HackAsync();
            await Task.Delay(50);
            nb.Print("done");
            """,
            message => operationsWhenScriptEnded = game.Current.Operations.Length,
            TestContext.Current.CancellationToken);

        Assert.Equal(1, operationsWhenScriptEnded);
        Assert.Empty(game.Current.Operations);

        timeProvider.Advance(HackDuration);
        Assert.Equal(0m, game.Current.PlayerMoney);
    }

    [Fact]
    public async Task RunAsync_ScriptFailsWithHackInFlight_CancelsTheOperation()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.RunAsync(
                """
                _ = nb.Server.HackAsync();
                await Task.Delay(50);
                throw new InvalidOperationException("boom");
                """,
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task RunAsync_HackWithoutCurrentServer_ThrowsScriptApiExceptionWithStableCode()
    {
        await using var game = CreateGame(new ManualTimeProvider(), connectPlayer: false);
        var host = new SourceScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(
            () => host.RunAsync("await nb.Server.HackAsync();", _ => { }, TestContext.Current.CancellationToken));

        Assert.Equal("not-connected", exception.Code);
    }

    [Fact]
    public async Task RunAsync_ScriptCanCatchScriptApiException_AndContinue()
    {
        await using var game = CreateGame(new ManualTimeProvider(), connectPlayer: false);
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync(
            """
            try { await nb.Server.HackAsync(); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            nb.Print("continued");
            """,
            output.Add,
            TestContext.Current.CancellationToken);

        Assert.Equal(["not-connected", "continued"], output);
    }

    [Fact]
    public async Task RunAsync_ConcurrentScripts_ReceiveOnlyTheirOwnOutput()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var firstOutput = new SynchronizedOutput();
        var secondOutput = new SynchronizedOutput();

        var first = host.RunAsync(
            "await nb.Server.HackAsync(); nb.Print(\"first\");",
            firstOutput.Add,
            TestContext.Current.CancellationToken);
        var second = host.RunAsync(
            "await nb.Server.HackAsync(); nb.Print(\"second\");",
            secondOutput.Add,
            TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 2);
        timeProvider.Advance(HackDuration);
        await Task.WhenAll(first, second).WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(["first"], firstOutput.Snapshot());
        Assert.Equal(["second"], secondOutput.Snapshot());
    }

    [Fact]
    public async Task RunAsync_CancelingOneScript_DoesNotCancelAnotherScriptsOperation()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var canceled = host.RunAsync(
            "await nb.Server.HackAsync();",
            _ => { },
            cancellation.Token);
        var survivor = host.RunAsync(
            "await nb.Server.HackAsync();",
            _ => { },
            TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 2);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => canceled);

        Assert.Single(game.Current.Operations);

        timeProvider.Advance(HackDuration);
        await survivor.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_CompletedScript_UnloadsItsAssemblyLoadContext()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);

        await host.RunAsync("nb.Print(\"unload me\");", _ => { }, TestContext.Current.CancellationToken);

        // Collectible contexts unload only after a garbage collection finds no remaining references.
        var unloaded = false;
        for (var attempt = 0; attempt < 50 && !unloaded; attempt++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            unloaded = !AppDomain.CurrentDomain.GetAssemblies()
                .Any(assembly => assembly.GetName().Name?.StartsWith("NullByte.Script.", StringComparison.Ordinal) == true);

            if (!unloaded)
                await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.True(unloaded, "The compiled script assembly is still loaded after its run finished.");
    }

    [Fact]
    public async Task RunAsync_GrowWeakenBackdoor_CompleteAgainstCurrentServer()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var output = new SynchronizedOutput();

        var execution = host.RunAsync("""
            var grow = await nb.Server.GrowAsync();
            nb.Print(grow.MoneyGrown > 0 ? "grew" : "no-grow");
            var weaken = await nb.Server.WeakenAsync();
            nb.Print(weaken.SecurityReduced > 0 ? "weakened" : "no-weaken");
            var backdoor = await nb.Server.BackdoorAsync();
            nb.Print(backdoor.Hostname);
            """, output.Add, TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 1);
        // Each queued operation registers only after the previous one completes,
        // so keep advancing manual time until the whole script finishes.
        for (var attempt = 0; attempt < 200 && !execution.IsCompleted; attempt++)
        {
            timeProvider.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        await execution.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(["grew", "weakened", "foodnstuff"], output.Snapshot());
    }

    [Fact]
    public async Task RunAsync_HackWithExplicitHostnameAndThreads_TargetsThatServer()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var output = new SynchronizedOutput();

        var execution = host.RunAsync("""
            var result = await nb.Server.HackAsync("other", threads: 2);
            nb.Print(result.Hostname);
            nb.Print(result.Succeeded ? "succeeded" : "failed");
            """, output.Add, TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 1);
        Assert.Equal("other", game.Current.Operations.Single().Target);
        timeProvider.Advance(TimeSpan.FromSeconds(1));
        await execution.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(["other", "succeeded"], output.Snapshot());
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_UnknownHostname_ScriptCatchesServerNotFoundCode()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            try { await nb.Server.HackAsync("no-such-server"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["server-not-found"], output);
    }

    [Fact]
    public async Task RunAsync_UndiscoveredHostname_ScriptCatchesServerNotDiscoveredCode()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            try { await nb.Server.HackAsync("secret"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["server-not-discovered"], output);
    }

    [Fact]
    public async Task RunAsync_InvalidThreads_ScriptCatchesInvalidThreadsCode()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            try { await nb.Server.HackAsync(threads: 0); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["invalid-threads"], output);
    }

    [Fact]
    public async Task RunAsync_ServerInspectors_ReturnDiscoveredServerValues()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print(await nb.Server.HasRootAccessAsync("other") ? "root" : "no-root");
            nb.Print(await nb.Server.GetServerRequiredHackingLevelAsync("other"));
            nb.Print(await nb.Server.GetServerMaxRamAsync("other"));
            nb.Print((await nb.Server.GetServerMoneyAvailableAsync("other")).ToString());
            var ports = await nb.Server.GetServerPortsAsync("other");
            nb.Print(ports[0].Port);
            nb.Print(ports[0].IsOpen ? "open" : "closed");
            var neighbours = await nb.Network.ScanAsync("foodnstuff");
            nb.Print(neighbours.Contains("other") ? "scanned" : "not-scanned");
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["root", "1", "8", "500", "ssh", "closed", "scanned"], output);
    }

    [Fact]
    public async Task RunAsync_NetworkConnect_ChangesCurrentServerAndReturnsConnectedHostname()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            var result = await nb.Network.ConnectAsync("other");
            nb.Print(result.Hostname);
            nb.Print(await nb.Server.GetServerMoneyAvailableAsync());
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["other", "500"], output);
    }

    [Fact]
    public async Task RunAsync_NetworkConnect_UndiscoveredTargetThrowsStableScriptApiException()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            try { await nb.Network.ConnectAsync("secret"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["server-not-discovered"], output);
    }

    [Fact]
    public async Task RunAsync_OpenPortAndNuke_ChangeVictimServerState()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            var opened = await nb.Server.OpenPortAsync("ssh", "victim");
            nb.Print(opened.Port);
            var nuked = await nb.Server.NukeAsync("victim");
            nb.Print(nuked.Hostname);
            nb.Print(await nb.Server.HasRootAccessAsync("victim") ? "rooted" : "not-rooted");
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["ssh", "victim", "rooted"], output);
    }

    [Fact]
    public async Task RunAsync_SleepAsync_PrintsOnlyAfterGameTimeElapses()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new SourceScriptHost(game);
        var output = new SynchronizedOutput();

        var execution = host.RunAsync("""
            nb.Print("before");
            await nb.SleepAsync(TimeSpan.FromMilliseconds(100));
            nb.Print("after");
            """, output.Add, TestContext.Current.CancellationToken);

        await WaitForOperationCountAsync(game, 1);
        Assert.Equal(["before"], output.Snapshot());

        timeProvider.Advance(TimeSpan.FromMilliseconds(200));
        await execution.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(["before", "after"], output.Snapshot());
    }

    [Fact]
    public async Task RunAsync_PrintObjectValue_WritesTextRepresentation()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new SourceScriptHost(game);
        var output = new List<string>();

        await host.RunAsync("""
            nb.Print(42);
            nb.Print(true);
            """, output.Add, TestContext.Current.CancellationToken);

        Assert.Equal(["42", "True"], output);
    }

    private static async Task WaitForOperationCountAsync(IGame game, int count)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(WaitLimit);

        while (game.Current.Operations.Length < count)
            await Task.Delay(5, timeout.Token);
    }

    private static IGame CreateGame(TimeProvider timeProvider, bool connectPlayer = true)
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var foodnstuff = new Server(
            new ServerId(Guid.NewGuid()),
            "foodnstuff",
            100,
            10_000,
            1,
            1,
            4,
            true,
            growthParameter: 50,
            ports: [ServerPort.Ssh, ServerPort.Ftp],
            requiredPorts: 1);
        var other = new Server(
            new ServerId(Guid.NewGuid()),
            "other",
            500,
            1_000,
            1,
            10,
            8,
            true,
            ports: [ServerPort.Ssh],
            requiredPorts: 1);
        var victim = new Server(
            new ServerId(Guid.NewGuid()),
            "victim",
            0,
            1_000,
            1,
            10,
            8,
            false,
            ports: [ServerPort.Ssh],
            requiredPorts: 0);
        var secret = new Server(
            new ServerId(Guid.NewGuid()), "secret", 500, 1_000, 1, 10, 8, true);
        network.AddServer(home);
        network.AddServer(foodnstuff);
        network.AddServer(other);
        network.AddServer(victim);
        network.AddServer(secret);
        network.Connect(home.Id, foodnstuff.Id);
        network.Connect(foodnstuff.Id, other.Id);
        network.Connect(foodnstuff.Id, victim.Id);

        var player = new Player(0, connectPlayer ? foodnstuff.Id : null);
        player.DiscoverServer(other.Id);
        player.DiscoverServer(victim.Id);
        player.AddProgram("nuke");
        player.AddProgram("brutessh");
        var state = new GameState(player, network, DateTimeOffset.UtcNow);
        var handlers = new CommandHandlerRegistry();
        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 0.1,
            HackDifficultyFactor = 0,
            HackDifficultyBase = 1,
            HackSkillBase = 0
        };
        var skills = new SkillFormulas(balance);
        var formulas = new ServerOperationFormulas(balance, skills);
        var mechanics = new ServerActionMechanics(formulas, new FixedRandomSource().NextDouble);
        handlers.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, mechanics));
        handlers.Register<GrowCommand, GrowResult>(new GrowCommandHandler(formulas, mechanics));
        handlers.Register<WeakenCommand, WeakenResult>(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register<BackdoorCommand, BackdoorResult>(new BackdoorCommandHandler(formulas, mechanics));
        handlers.Register<SleepCommand, bool>(new SleepCommandHandler());
        handlers.Register<ConnectCommand, ConnectResult>(new ConnectCommandHandler());
        var catalog = new ProgramCatalog(
        [
            new("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"]),
            new("brutessh", "BruteSSH", "Open SSH.", 1_000m, ["port.ssh"])
        ],
        new GameplayProgressionCatalog(
            new[]
            {
                "action.nuke", "port.ssh", "network.inspect", "network.scan", "network.connect", "player.profile",
                "scripts.execute", "scripts.inspect", "scripts.control", "botnet.inspect", "cloud.inspect",
                "activities.manage", "factions.inspect", "augmentations.inspect"
            }.Select(id => new ProgressionCapability(id, id, id, true, null)).ToImmutableArray(),
            [],
            []));
        var capabilityAvailability = new CapabilityAvailability(catalog);
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills, catalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(catalog));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());
        queries.Register(new GetServerDetailsByHostnameQueryHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            options: new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider),
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty,
            progressionCatalog: catalog.Progression,
            capabilityAvailability: capabilityAvailability);
    }

    private sealed class SynchronizedOutput
    {
        private readonly List<string> lines = [];

        public void Add(string line)
        {
            lock (lines)
                lines.Add(line);
        }

        public string[] Snapshot()
        {
            lock (lines)
                return lines.ToArray();
        }
    }

    private sealed class FixedRandomSource : IRandomSource
    {
        public double NextDouble() => 0;
    }
}
