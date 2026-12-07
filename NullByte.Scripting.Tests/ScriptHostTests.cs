using NullByte.Core.GameRuntime;
using NullByte.Core.Gameplay;
using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Scripting;

namespace NullByte.Scripting.Tests;

public sealed class ScriptHostTests
{
    [Fact]
    public async Task RunAsync_ValidScript_ExecutesAndPublishesOutput()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);
        var output = new List<string>();
        host.OutputProduced += output.Add;

        await host.RunAsync("""
            nb.Print("before");
            nb.Print("after");
            """, TestContext.Current.CancellationToken);

        Assert.Equal(["before", "after"], output);
    }

    [Fact]
    public async Task RunAsync_AfterSessionReplacement_UsesReplacementGame()
    {
        var original = CreateGame();
        var replacement = CreateGame();
        await using var session = new GameSession(original);
        var host = new ScriptHost(session);

        await session.ReplaceAsync(replacement);
        await host.RunAsync("await nb.HackAsync(\"foodnstuff\");", TestContext.Current.CancellationToken);

        Assert.True(replacement.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_UsingDirectiveAndTypeDeclaration_CompilesAndExecutes()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);
        var output = new List<string>();
        host.OutputProduced += output.Add;

        await host.RunAsync("""
            using System.Text;
            nb.Print(ShowcaseMessage.Create());
            public static class ShowcaseMessage
            {
                public static string Create() => new StringBuilder("compiled").ToString();
            }
            """, TestContext.Current.CancellationToken);

        Assert.Equal(["compiled"], output);
    }

    [Fact]
    public async Task RunAsync_InvalidScript_ReportsCompilerDiagnostics()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptCompilationException>(
            () => host.RunAsync("this is not valid C#;", TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Diagnostics);
    }

    [Fact]
    public async Task RunAsync_RuntimeFailure_PropagatesScriptException()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => host.RunAsync(
                "throw new InvalidOperationException(\"script failed\");",
                TestContext.Current.CancellationToken));

        Assert.Equal("script failed", exception.Message);
    }

    [Fact]
    public async Task RunAsync_CoreReference_IsNotAvailableToPlayerScript()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);

        var exception = await Assert.ThrowsAsync<ScriptCompilationException>(
            () => host.RunAsync(
                "nb.Print(typeof(NullByte.Core.GameRuntime.IGame).Name);",
                TestContext.Current.CancellationToken));

        Assert.NotEmpty(exception.Diagnostics);
    }

    [Fact]
    public async Task RunAsync_AwaitedHack_PrintsOnlyAfterHackCompletes()
    {
        await using var game = CreateGame();
        var host = new ScriptHost(game);
        var output = new List<string>();
        host.OutputProduced += output.Add;

        await host.RunAsync("""
            nb.Print("starting");
            var result = await nb.HackAsync("foodnstuff");
            nb.Print(result.Succeeded ? "hack complete" : "hack failed");
            """, TestContext.Current.CancellationToken);

        Assert.Equal(["starting", "hack complete"], output);
        Assert.True(game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task RunAsync_CanceledScript_CancelsItsPendingHack()
    {
        await using var game = CreateGame(TimeSpan.FromSeconds(2));
        var host = new ScriptHost(game);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);

        var execution = host.RunAsync(
            """
            await nb.HackAsync("foodnstuff");
            nb.Print("should not be printed");
            """,
            cancellation.Token);

        await WaitForPendingOperationAsync(game, TestContext.Current.CancellationToken);
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => execution);
        Assert.Equal(0m, game.Current.PlayerMoney);
        Assert.Empty(game.Current.Operations);
    }

    private static async Task WaitForPendingOperationAsync(IGame game, CancellationToken cancellationToken)
    {
        var timeout = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (game.Current.Operations.Length == 0 && DateTime.UtcNow < timeout)
            await Task.Delay(5, cancellationToken);

        Assert.NotEmpty(game.Current.Operations);
    }

    private static IGame CreateGame(TimeSpan? hackDuration = null)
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
            false));

        var state = new GameState(new Player(0), network, DateTimeOffset.UtcNow);
        var handlers = new CommandHandlerRegistry();
        handlers.Register<HackCommand, HackResult>(
            new HackCommandHandler(
                new HackConfiguration(hackDuration ?? TimeSpan.FromMilliseconds(100), 1, 0.10m, 0.1),
                new FixedRandomSource()));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromMilliseconds(10)));
    }

    private sealed class FixedRandomSource : IRandomSource
    {
        public double NextDouble() => 0;
    }
}
