using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class TutorialFlowTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 256,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task FreshTutorialRun_ProgressesFromStatusToFirstScriptAndUnlocksSystem()
    {
        var time = new FakeTimeProvider();
        var contentSetup = TestSetup.CheckedIn;
        var setup = contentSetup with
        {
            RandomSeed = 0,
            Balance = contentSetup.Balance with
            {
                HackingChanceMultiplier = 1000d,
                HackTimeMultiplier = 0.1d,
                AnalyzeDurationSeconds = 0.1d
            }
        };
        using var host = TerminalTestHost.Create(
            time: time,
            loopOptions: StepOptions,
            setup: setup,
            mode: ProgressionMode.Tutorial);

        Assert.Contains(UnlockIds.PlayerInspect, host.Game.Current.Unlocks.Unlocked);
        Assert.DoesNotContain(UnlockIds.HostControls, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(host.Game.Current.Narrative.Entries, entry => entry.DefinitionId == "system.initialization");
        Assert.Null(host.Catalog.FindAvailable("help"));

        var status = await host.Terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Money: $1,000.00");
        Assert.Contains(UnlockIds.HostControls, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.NetworkScan, host.Game.Current.Unlocks.Unlocked);

        var scan = await host.Terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("Newly discovered", StringComparison.Ordinal));
        Assert.Contains(UnlockIds.NetworkAnalyze, host.Game.Current.Unlocks.Unlocked);

        var analyzeTask = host.Terminal.ExecuteAsync("analyze n00dles", TestCancellation);
        var analyzeOperation = await WaitForActiveOperationAsync(host.Game, TestCancellation);
        time.Advance(analyzeOperation.Duration + TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        var analyzed = await analyzeTask.WaitAsync(TimeSpan.FromSeconds(10), TestCancellation);
        Assert.Contains(analyzed, entry => entry.Text == "Server: n00dles");
        Assert.Contains(UnlockIds.NetworkConnect, host.Game.Current.Unlocks.Unlocked);

        var connected = await host.Terminal.ExecuteAsync("connect n00dles", TestCancellation);
        Assert.Contains(connected, entry => entry.Text == "Connected to n00dles.");
        Assert.Contains(UnlockIds.ServerRootAccess, host.Game.Current.Unlocks.Unlocked);

        var buyNuke = await host.Terminal.ExecuteAsync("programs buy nuke", TestCancellation);
        Assert.Contains(buyNuke, entry => entry.Text.Contains("Bought NUKE", StringComparison.Ordinal));
        Assert.Contains(UnlockIds.ActionNuke, host.Game.Current.Unlocks.Unlocked);

        var nuked = await host.Terminal.ExecuteAsync("nuke", TestCancellation);
        Assert.Contains(nuked, entry => entry.Text == "Root access granted on n00dles.");
        Assert.Contains(UnlockIds.ServerOperations, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ServerBackdoor, host.Game.Current.Unlocks.Unlocked);

        var hackTask = host.Terminal.ExecuteAsync("hack", TestCancellation);
        var hackOperation = await WaitForActiveOperationAsync(host.Game, TestCancellation);
        time.Advance(hackOperation.Duration + TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        var hacked = await hackTask.WaitAsync(TimeSpan.FromSeconds(10), TestCancellation);
        Assert.Contains(hacked, entry => entry.Text.Contains("Hack complete on n00dles", StringComparison.Ordinal));
        Assert.Contains(UnlockIds.FilesNavigation, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.FilesRead, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.FilesManage, host.Game.Current.Unlocks.Unlocked);

        const string source = """
            using NullByte.ScriptApi;

            var botnet = await nb.Botnet.GetStateAsync();
            nb.Print($"BOTNET_OK:{botnet.ProductionPerSecond}");
            """;
        var written = await host.Game.SendAsync(
            new WriteFileCommand("first.cs", source),
            Actor.Terminal,
            TestCancellation);
        Assert.True(written.IsSuccess, written.Message);
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        Assert.Contains(UnlockIds.ScriptsExecute, host.Game.Current.Unlocks.Unlocked);

        var scriptOutput = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = host.Terminal.Notifications
            .Where(entry => entry.Text.StartsWith("BOTNET_OK:", StringComparison.Ordinal))
            .Subscribe(entry => scriptOutput.TrySetResult(entry));
        var run = await host.Terminal.ExecuteAsync("run first.cs", TestCancellation);
        Assert.Empty(run);
        var output = await scriptOutput.Task.WaitAsync(TimeSpan.FromSeconds(30), TestCancellation);
        Assert.Equal("BOTNET_OK:0", output.Text);

        Assert.Contains(UnlockIds.BotnetInspect, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.SystemDialog, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ScriptsInspect, host.Game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ScriptsControl, host.Game.Current.Unlocks.Unlocked);
        Assert.NotNull(host.Catalog.FindAvailable("system"));
        var system = await host.Terminal.ExecuteAsync("system", TestCancellation);
        Assert.Contains(system, entry => entry.Text == "  [pending] Process baseline (scene.baseline)");
        Assert.Contains(host.Game.Current.Narrative.Entries, entry => entry.DefinitionId == "system.script-started");

        var journal = await host.Terminal.ExecuteAsync("journal", TestCancellation);
        var journalText = string.Join("\n", journal.Select(entry => entry.Text));
        Assert.Contains("SYSTEM INITIALIZATION", journalText, StringComparison.Ordinal);
        Assert.Contains("Status inspection complete.", journalText, StringComparison.Ordinal);
        Assert.Contains("Network scan complete.", journalText, StringComparison.Ordinal);
        Assert.Contains("Operation completed: n00dles", journalText, StringComparison.Ordinal);
        Assert.Contains("File created: first.cs", journalText, StringComparison.Ordinal);
        Assert.Contains("Script launched: first.cs", journalText, StringComparison.Ordinal);
    }

    private static async Task<OperationView> WaitForActiveOperationAsync(IGame game, CancellationToken cancellationToken)
    {
        var active = new TaskCompletionSource<OperationView>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                active.TrySetResult(view.Operations.Active[0]);
        });
        var current = game.Current;
        if (!current.Operations.Active.IsDefaultOrEmpty)
            active.TrySetResult(current.Operations.Active[0]);
        return await active.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
    }
}
