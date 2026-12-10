using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.ScriptApi;
using NullByte.Scripting.Tests.Infrastructure;
using NullByte.Domain.Activities;

namespace NullByte.Scripting.Tests;

public sealed class ScriptHostTests
{
    private static readonly TimeSpan HackDuration = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task RunAsync_ValidScript_ExecutesAndPublishesOutput()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new ScriptHost(game);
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
        var host = new ScriptHost(session);

        await session.ReplaceAsync(replacement);
        await host.RunAsync(
            "await nb.HackAsync(\"foodnstuff\");",
            _ => { },
            TestContext.Current.CancellationToken);

        Assert.True(replacement.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_UsingDirectiveAndTypeDeclaration_CompilesAndExecutes()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new ScriptHost(game);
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
        var host = new ScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptCompilationException>(
            () => host.RunAsync("this is not valid C#;", _ => { }, TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Diagnostics);
    }

    [Fact]
    public async Task RunAsync_RuntimeFailure_PropagatesScriptException()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new ScriptHost(game);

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
        var host = new ScriptHost(game);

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
        var host = new ScriptHost(game);
        var output = new SynchronizedOutput();

        var execution = host.RunAsync("""
            nb.Print("starting");
            var result = await nb.HackAsync("foodnstuff");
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
        var host = new ScriptHost(game);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var execution = host.RunAsync(
            """
            await nb.HackAsync("foodnstuff");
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
        var host = new ScriptHost(game);
        var operationsWhenScriptEnded = -1;

        await host.RunAsync(
            """
            _ = nb.HackAsync("foodnstuff");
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
        var host = new ScriptHost(game);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.RunAsync(
                """
                _ = nb.HackAsync("foodnstuff");
                await Task.Delay(50);
                throw new InvalidOperationException("boom");
                """,
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.Empty(game.Current.Operations);
    }

    [Fact]
    public async Task RunAsync_HackOfUnknownServer_ThrowsScriptApiExceptionWithStableCode()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new ScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptApiException>(
            () => host.RunAsync(
                "await nb.HackAsync(\"missing\");",
                _ => { },
                TestContext.Current.CancellationToken));

        Assert.Equal("server-not-found", exception.Code);
    }

    [Fact]
    public async Task RunAsync_ScriptCanCatchScriptApiException_AndContinue()
    {
        await using var game = CreateGame(new ManualTimeProvider());
        var host = new ScriptHost(game);
        var output = new List<string>();

        await host.RunAsync(
            """
            try { await nb.HackAsync("missing"); }
            catch (ScriptApiException exception) { nb.Print(exception.Code); }
            nb.Print("continued");
            """,
            output.Add,
            TestContext.Current.CancellationToken);

        Assert.Equal(["server-not-found", "continued"], output);
    }

    [Fact]
    public async Task RunAsync_ConcurrentScripts_ReceiveOnlyTheirOwnOutput()
    {
        var timeProvider = new ManualTimeProvider();
        await using var game = CreateGame(timeProvider);
        var host = new ScriptHost(game);
        var firstOutput = new SynchronizedOutput();
        var secondOutput = new SynchronizedOutput();

        var first = host.RunAsync(
            "await nb.HackAsync(\"foodnstuff\"); nb.Print(\"first\");",
            firstOutput.Add,
            TestContext.Current.CancellationToken);
        var second = host.RunAsync(
            "await nb.HackAsync(\"foodnstuff\"); nb.Print(\"second\");",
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
        var host = new ScriptHost(game);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var canceled = host.RunAsync(
            "await nb.HackAsync(\"foodnstuff\");",
            _ => { },
            cancellation.Token);
        var survivor = host.RunAsync(
            "await nb.HackAsync(\"foodnstuff\");",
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
        var host = new ScriptHost(game);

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

    private static async Task WaitForOperationCountAsync(IGame game, int count)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(WaitLimit);

        while (game.Current.Operations.Length < count)
            await Task.Delay(5, timeout.Token);
    }

    private static IGame CreateGame(TimeProvider timeProvider)
    {
        var network = new Network();
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "home",
            0,
            0,
            1,
            1,
            8,
            true));
        network.AddServer(new Server(
            new ServerId(Guid.NewGuid()),
            "foodnstuff",
            100,
            100,
            1,
            1,
            4,
            true));

        var state = new GameState(new Player(0), network, DateTimeOffset.UtcNow);
        var handlers = new CommandHandlerRegistry();
        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 0.1,
            HackDifficultyFactor = 0,
            HackDifficultyBase = 1,
            HackSkillBase = 0
        };
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var mechanics = new ServerActionMechanics(formulas, new FixedRandomSource().NextDouble);
        handlers.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, mechanics));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            options: new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider), activityCatalog: ActivityCatalog.Empty);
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
