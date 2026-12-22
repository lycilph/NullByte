using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class NetworkProgramCommandsTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecuteAsync_Analyze_WaitsForFixedTwoSecondOperationAndReportsDetails()
    {
        var time = new FakeTimeProvider();
        using var host = TerminalTestHost.Create(
            time: time,
            loopOptions: new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            });

        var home = await RunAnalyzeAsync(host, "analyze", time);
        Assert.Contains(home, entry => entry.Text == "Server: home");
        Assert.Contains(home, entry => entry.Text == "Root access: Yes");
        Assert.Contains(home, entry => entry.Text == "Backdoor: Not installed");
        Assert.Contains(home, entry => entry.Text == "Ports [required 0]:");
        Assert.Contains(home, entry => entry.Text == "  none");
        Assert.Contains(home, entry => entry.Text == "Money: $0 / $0");
        Assert.Contains(home, entry => entry.Text == "Security: 1.00 / 1.00");
        Assert.Contains(home, entry => entry.Text == "Hacking level required: 1");
        Assert.Contains(home, entry => entry.Text == "RAM: 8.00 GB");

        await host.Terminal.ExecuteAsync("scan", TestCancellation);
        var kiosk = await RunAnalyzeAsync(host, "analyze kiosk-04", time);
        Assert.Contains(kiosk, entry => entry.Text == "Server: kiosk-04");
        Assert.Contains(kiosk, entry => entry.Text == "Root access: No");
        Assert.Contains(kiosk, entry => entry.Text == "Backdoor: Not installed");
        Assert.Contains(kiosk, entry => entry.Text == "Ports [required 1]:");
        Assert.Contains(kiosk, entry => entry.Text == "  ssh: Closed");
        Assert.Contains(kiosk, entry => entry.Text == "Money: $60,000 / $120,000");
        Assert.Contains(kiosk, entry => entry.Text == "Security: 5.00 / 2.00");
        Assert.Contains(kiosk, entry => entry.Text == "Hacking level required: 3");
        Assert.Contains(kiosk, entry => entry.Text == "Growth: 25.00");
        Assert.Contains(kiosk, entry => entry.Text == "Base difficulty: 5.00");
        Assert.Contains(kiosk, entry => entry.Text == "RAM: 4.00 GB");

        await host.Terminal.ExecuteAsync("connect kiosk-04", TestCancellation);
        await host.Game.SendAsync(new EarnMoneyCommand(1_000m), Actor.Terminal, TestCancellation);
        await host.Terminal.ExecuteAsync("programs buy brutessh", TestCancellation);
        await host.Terminal.ExecuteAsync("openport ssh", TestCancellation);
        await host.Game.SendAsync(new SetHackingLevelCommand(5), Actor.Ui, TestCancellation);
        await host.Terminal.ExecuteAsync("nuke", TestCancellation);
        var rooted = await RunAnalyzeAsync(host, "analyze", time);
        Assert.Contains(rooted, entry => entry.Text == "Server: kiosk-04");
        Assert.Contains(rooted, entry => entry.Text == "Root access: Yes");
        Assert.Contains(rooted, entry => entry.Text == "  ssh: Open");

        var missing = await host.Terminal.ExecuteAsync("analyze missing", TestCancellation);
        Assert.Contains(missing, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("No server named", StringComparison.Ordinal));
        var usage = await host.Terminal.ExecuteAsync("analyze a b", TestCancellation);
        Assert.Contains(usage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));
    }

    private static async Task<IReadOnlyList<TerminalEntry>> RunAnalyzeAsync(
        TerminalTestHost host,
        string input,
        FakeTimeProvider time)
    {
        var execution = host.Terminal.ExecuteAsync(input, TestCancellation);
        var duration = await WaitForActiveOperationDurationAsync(host.Game, TestCancellation);
        Assert.Equal(TimeSpan.FromSeconds(2), duration);
        Assert.False(execution.IsCompleted);
        time.Advance(duration + TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        return await execution.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
    }

    [Fact]
    public async Task ExecuteAsync_ProgramsPortsRootAndTimedActions_CompleteNetworkCycle()
    {
        var time = new FakeTimeProvider();
        using var host = TerminalTestHost.Create(
            time: time,
            loopOptions: new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 4096,
                MaxBatchSize = 32
            });
        Assert.True((await host.Game.SendAsync(
            new EarnMoneyCommand(1_000m),
            Actor.Terminal,
            TestCancellation)).IsSuccess);

        var listed = await host.Terminal.ExecuteAsync("programs", TestCancellation);
        Assert.Contains(
            listed,
            entry => entry.Text.Contains("BruteSSH (brutessh)", StringComparison.Ordinal) &&
                entry.Text.Contains("$1,000", StringComparison.Ordinal) &&
                entry.Text.Contains("available", StringComparison.Ordinal));

        var bought = await host.Terminal.ExecuteAsync("programs buy brutessh", TestCancellation);
        Assert.Contains(bought, entry => entry.Text == "Bought BruteSSH for $1,000.");
        var boughtAgain = await host.Terminal.ExecuteAsync("programs buy BruteSSH", TestCancellation);
        Assert.Contains(boughtAgain, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("already own", StringComparison.Ordinal));

        var scan = await host.Terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("kiosk-04", StringComparison.Ordinal));
        var connect = await host.Terminal.ExecuteAsync("connect kiosk-04", TestCancellation);
        Assert.Contains(connect, entry => entry.Text == "Connected to kiosk-04.");
        Assert.True((await host.Game.SendAsync(
            new SetHackingLevelCommand(5),
            Actor.Ui,
            TestCancellation)).IsSuccess);

        var openPort = await host.Terminal.ExecuteAsync("openport ssh", TestCancellation);
        Assert.Contains(openPort, entry => entry.Text == "Opened ssh on kiosk-04 (1/1 required ports).");
        var nuke = await host.Terminal.ExecuteAsync("nuke", TestCancellation);
        Assert.Contains(nuke, entry => entry.Text == "Root access granted on kiosk-04.");

        var growEntries = await RunTimedAsync(host, "grow 1", time);
        Assert.Contains(growEntries, entry => entry.Text.StartsWith("Grow complete on kiosk-04:", StringComparison.Ordinal));
        var weakenEntries = await RunTimedAsync(host, "weaken 1", time);
        Assert.Contains(weakenEntries, entry => entry.Text.StartsWith("Weaken complete on kiosk-04:", StringComparison.Ordinal));
        var backdoorEntries = await RunTimedAsync(host, "backdoor", time);
        Assert.Contains(
            backdoorEntries,
            entry => entry.Text == "Backdoor installed on kiosk-04. You can now connect to it directly from anywhere.");

        var details = await host.Game.QueryAsync(new GetServerDetailsQuery("kiosk-04"), TestCancellation);
        Assert.NotNull(details);
        Assert.Equal([ServerPort.Ssh], details.OpenPorts);
        Assert.True(details.HasRootAccess);
        Assert.True(details.HasBackdoor);
        Assert.Equal("kiosk-04", host.Game.Current.Player.CurrentServer);
        Assert.Empty(host.Game.Current.Operations.Active);
    }

    private static async Task<IReadOnlyList<TerminalEntry>> RunTimedAsync(
        TerminalTestHost host,
        string input,
        FakeTimeProvider time)
    {
        var execution = host.Terminal.ExecuteAsync(input, TestCancellation);
        var duration = await WaitForActiveOperationDurationAsync(host.Game, TestCancellation);
        Assert.False(execution.IsCompleted);
        time.Advance(duration + TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        return await execution.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
    }

    private static async Task<TimeSpan> WaitForActiveOperationDurationAsync(
        IGame game,
        CancellationToken cancellationToken)
    {
        var activeOperation = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                activeOperation.TrySetResult(view.Operations.Active[0].Duration);
        });
        var current = game.Current;
        if (!current.Operations.Active.IsDefaultOrEmpty)
            activeOperation.TrySetResult(current.Operations.Active[0].Duration);

        return await activeOperation.Task.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
    }
}
