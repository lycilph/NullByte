using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Scripting.Runtime;
using NullByte.Scripting.Tests.Infrastructure;

namespace NullByte.Scripting.Tests.Runtime;

public sealed class ScriptServiceTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task StartAsync_RootedHostFileWithArgs_RunsAndPublishesOutput()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "hello.cx", ["world"], 1, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.FailureMessage);
        Assert.True(result.Pid > 0);
        await world.WaitForOutputAsync("hello world");
    }

    [Fact]
    public async Task StartAsync_ScriptWithoutHostnameArgument_TargetsHostServer()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var result = await world.Service.StartAsync(
            "other", "remote.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await WaitForConditionAsync(() => world.Game.Current.Operations.Any(operation => operation.Type == "hack"));
        Assert.Equal("other", world.Game.Current.Operations.Single().Target);

        await AdvanceUntilAsync(timeProvider, () => world.OutputContains("other"));
        Assert.True(world.Game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task StartAsync_HostWithoutRootAccess_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "victim", "hello.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("root access", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(world.Service.ProcessesRunning("victim"));
    }

    [Fact]
    public async Task StartAsync_UnknownFile_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "missing.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("not found", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StartAsync_UnknownServer_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "no-such-server", "hello.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task StartAsync_ScriptExceedingHostRam_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "big.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("RAM", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(world.Service.ProcessesRunning("foodnstuff"));
    }

    [Fact]
    public async Task MeasureRamAsync_PrintOnlyScript_ReturnsBasePlusPrintCost()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamAsync(
            "foodnstuff", "hello.cx", TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6 + 0.1, measured.RamCost, precision: 6);
    }

    [Fact]
    public async Task MeasureRamForSourceAsync_UnsavedSource_ReturnsTotalAndBreakdown()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamForSourceAsync(
            "foodnstuff",
            "unsaved.cx",
            """
            await nb.HackAsync();
            await nb.ScanAsync();
            nb.Print("x");
            """,
            TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6 + 1.7 + 0.2 + 0.1, measured.RamCost, precision: 6);
        Assert.Equal(
            ["Base cost", "nb.HackAsync", "nb.ScanAsync", "nb.Print"],
            measured.Breakdown!.Select(entry => entry.Label));
        Assert.Equal(
            [1.6, 1.7, 0.2, 0.1],
            measured.Breakdown!.Select(entry => entry.RamCost));
    }

    [Fact]
    public async Task MeasureRamForSourceAsync_SourceIncludingSavedLibrary_CountsIncludedApiCalls()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamForSourceAsync(
            "foodnstuff",
            "uses-lib.cx",
            """
            #include "api-lib.cx"
            await ApiLib.GoAsync(nb);
            """,
            TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, string.Join("\n", measured.Diagnostics));
        Assert.Equal(1.6 + 1.7, measured.RamCost, precision: 6);
        Assert.Contains(measured.Breakdown!, entry => entry.Label == "nb.GrowAsync");
    }

    [Fact]
    public async Task MeasureRamForSourceAsync_SemanticError_ReturnsStructuredDiagnostics()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamForSourceAsync(
            "foodnstuff",
            "broken.cx",
            "nb.NoSuchMethod();",
            TestContext.Current.CancellationToken);

        Assert.False(measured.Succeeded);
        var diagnostic = Assert.Single(measured.SourceDiagnostics!);
        Assert.Equal("broken.cx", diagnostic.File);
        Assert.Equal(1, diagnostic.Line);
        Assert.True(diagnostic.Column > 0);
        Assert.Equal(NullByte.Core.Scripting.ScriptRamDiagnosticSeverity.Error, diagnostic.Severity);
        Assert.False(string.IsNullOrWhiteSpace(diagnostic.Message));
    }

    [Fact]
    public async Task MeasureRamForSourceAsync_UnknownServer_Fails()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamForSourceAsync(
            "no-such-server",
            "unsaved.cx",
            "nb.Print(1);",
            TestContext.Current.CancellationToken);

        Assert.False(measured.Succeeded);
        Assert.Contains("Unknown server", measured.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Kill_RunningHackProcess_CancelsOperationAndReleasesRam()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);
        Assert.True(world.Service.GetUsedRam("foodnstuff") > 0);
        Assert.True(world.Service.ScriptRunning("hack.cx", "foodnstuff"));

        Assert.True(world.Service.Kill(started.Pid));
        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await WaitForConditionAsync(() => world.Game.Current.Operations.IsEmpty);
        await WaitForConditionAsync(() => world.Service.GetUsedRam("foodnstuff") == 0);

        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
        Assert.Equal(0m, world.Game.Current.PlayerMoney);
        Assert.Empty(world.Game.Current.Operations);
    }

    [Fact]
    public async Task StartAsync_UnawaitedChildTask_CannotStartGameplayAfterParentCompletes()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "fire-and-forget.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Empty(world.Game.Current.Operations);
        Assert.Equal(0m, world.Game.Current.PlayerMoney);
    }

    [Fact]
    public async Task RunAsync_FromRunningScript_StartsChildOnSameHost()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "parent.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await world.WaitForOutputAsync("child ran");
        await world.WaitForOutputAsync("parent-ok");
    }

    [Fact]
    public async Task StartAsync_ScriptIncludingLibrary_RunsIncludedCode()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "libmain.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await world.WaitForOutputAsync("from-lib");
    }

    [Fact]
    public async Task StartAsync_AfterSessionReplacement_CancelsRunningProcesses()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var replacement = CreateGame(new ManualTimeProvider());
        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);

        await world.Session.ReplaceAsync(replacement);

        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await WaitForConditionAsync(() => world.Game.Current.Operations.IsEmpty);
        await WaitForConditionAsync(() => world.Service.GetUsedRam("foodnstuff") == 0);
        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
    }

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private static async Task AdvanceUntilAsync(ManualTimeProvider timeProvider, Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        while (!condition())
        {
            timeProvider.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class World : IAsyncDisposable
    {
        private readonly List<string> output = [];
        private readonly object outputGate = new();

        public required Game Game { get; init; }
        public required GameSession Session { get; init; }
        public required ScriptService Service { get; init; }

        public bool OutputContains(string line)
        {
            lock (outputGate)
                return output.Contains(line);
        }

        public async Task WaitForOutputAsync(string line) =>
            await WaitForConditionAsync(() => OutputContains(line));

        public void RecordOutput(string line)
        {
            lock (outputGate)
                output.Add(line);
        }

        public async ValueTask DisposeAsync()
        {
            Service.Dispose();
            await Session.DisposeAsync();
        }
    }

    private static World CreateWorld(ManualTimeProvider? timeProvider = null)
    {
        var game = CreateGame(timeProvider ?? new ManualTimeProvider());
        var session = new GameSession(game);
        var service = new ScriptService(session);
        var world = new World { Game = (Game)game, Session = session, Service = service };
        service.ProcessOutput += (_, line) => world.RecordOutput(line);
        return world;
    }

    private static IGame CreateGame(TimeProvider timeProvider)
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var foodnstuff = new Server(
            new ServerId(Guid.NewGuid()), "foodnstuff", 100, 10_000, 1, 1, 8, true, growthParameter: 50);
        var other = new Server(
            new ServerId(Guid.NewGuid()), "other", 500, 1_000, 1, 10, 8, true,
            ports: [ServerPort.Ssh], requiredPorts: 1);
        var victim = new Server(
            new ServerId(Guid.NewGuid()), "victim", 0, 1_000, 1, 10, 8, false);
        var secret = new Server(new ServerId(Guid.NewGuid()), "secret", 500, 1_000, 1, 10, 8, true);
        network.AddServer(home);
        network.AddServer(foodnstuff);
        network.AddServer(other);
        network.AddServer(victim);
        network.AddServer(secret);
        network.Connect(home.Id, foodnstuff.Id);
        network.Connect(foodnstuff.Id, other.Id);

        var player = new Player(0, foodnstuff.Id);
        player.DiscoverServer(other.Id);
        player.DiscoverServer(victim.Id);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);

        state.FileSystem.WriteFile(foodnstuff.Id, "hello.cx", """
            nb.Print($"hello {args[0]}");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "hack.cx", """
            await nb.HackAsync();
            nb.Print("hack done");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "child.cx", """
            nb.Print("child ran");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "parent.cx", """
            var pid = await nb.RunAsync("child.cx");
            nb.Print(pid > 0 ? "parent-ok" : "parent-fail");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "fire-and-forget.cx", """
            async Task Later()
            {
                await Task.Delay(50);
                await nb.HackAsync();
            }
            _ = Later();
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "lib.cx", """
            public static class Lib { public static string Value() => "from-lib"; }
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "api-lib.cx", """
            using System.Threading.Tasks;
            using NullByte.ScriptApi;

            public static class ApiLib
            {
                public static async Task GoAsync(IScriptApi api) => await api.GrowAsync();
            }
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "libmain.cx", """
            #include "lib.cx"
            nb.Print(Lib.Value());
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "big.cx", """
            await nb.HackAsync();
            await nb.GrowAsync();
            await nb.WeakenAsync();
            await nb.BackdoorAsync();
            await nb.SleepAsync(TimeSpan.FromSeconds(1));
            await nb.ScanAsync();
            await nb.GetServerMoneyAvailableAsync();
            await nb.GetServerMaxMoneyAsync();
            await nb.GetServerSecurityLevelAsync();
            await nb.GetServerMinSecurityLevelAsync();
            await nb.GetServerRequiredHackingLevelAsync();
            await nb.GetServerNumPortsRequiredAsync();
            await nb.GetServerPortsAsync();
            await nb.GetServerMaxRamAsync();
            await nb.GetServerUsedRamAsync();
            await nb.HasRootAccessAsync();
            await nb.NukeAsync();
            await nb.OpenPortAsync("ssh");
            nb.Print("big");
            """);
        state.FileSystem.WriteFile(other.Id, "remote.cx", """
            var result = await nb.HackAsync();
            nb.Print(result.TargetHostname);
            """);
        state.FileSystem.WriteFile(victim.Id, "hello.cx", """
            nb.Print("victim hello");
            """);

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
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills));
        var catalog = new ProgramCatalog([new("brutessh", "BruteSSH", "Open SSH.", 1_000m, [])]);
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(catalog));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());
        queries.Register(new GetServerDetailsByHostnameQueryHandler());
        queries.Register(new GetFileContentQueryHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            options: new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider),
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty);
    }

    private sealed class FixedRandomSource : IRandomSource
    {
        public double NextDouble() => 0;
    }
}
