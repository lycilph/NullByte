using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests;

public sealed class CommandTerminalTests
{
    private static readonly TimeSpan ScriptNotificationTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static GameRuntime CreateRuntime() => CreateRuntime(TimeProvider.System);

    private static GameRuntime CreateRuntime(TimeProvider timeProvider) => CreateRuntime(
        TestSetup.Starter with
        {
            RandomSeed = 0,
            Mode = GameMode.Freeplay
        },
        timeProvider);

    private static GameRuntime CreateLockedRuntime() => CreateRuntime(TestSetup.Starter with
    {
        RandomSeed = 0,
        Mode = GameMode.Tutorial,
        InitialUnlocks = [.. TestSetup.Starter.Content.Unlocks
            .Select(unlock => unlock.Id)
            .Where(id => id != UnlockIds.NetworkConnect)]
    });

    private static GameRuntime CreateRuntime(GameSetup setup) => CreateRuntime(setup, TimeProvider.System);

    private static GameRuntime CreateRuntime(GameSetup setup, TimeProvider timeProvider) => new(
        setup,
        new GameLoopOptions
        {
            FixedStep = TimeSpan.FromHours(1),
            MaxStepsPerIteration = 1,
            MaxBatchSize = 32
        },
        timeProvider,
        TaskPoolScheduler.Default);

    [Fact]
    public async Task ExecuteAsync_Help_ListsAvailableCommands()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var entries = await terminal.ExecuteAsync("help", TestCancellation);

        Assert.NotEmpty(entries);
        Assert.Contains(entries, entry => entry.Text.Contains("scan", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Text.Contains("connect <server>", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Text.Contains("hack", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Text.Contains("journal", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Text.Contains("exit", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_NonWhitespaceInput_RecordsHistoryAndSkipsConsecutiveDuplicates()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        await terminal.ExecuteAsync("help", TestCancellation);
        await terminal.ExecuteAsync("   ", TestCancellation);
        await terminal.ExecuteAsync("unknown", TestCancellation);
        await terminal.ExecuteAsync("help", TestCancellation);

        Assert.Equal(["help", "unknown", "help"], terminal.History.Entries);
    }

    [Fact]
    public async Task ExecuteAsync_Exit_CancelsRunningScriptsBeforeRequestingApplicationShutdown()
    {
        using var runtime = CreateRuntime(new FakeTimeProvider());
        var exitRequested = false;
        var terminal = new CommandTerminal(
            runtime,
            new ScriptRuntime(runtime),
            exitApplication: () => exitRequested = true);
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);

        const string script = "using NullByte.ScriptApi; await nb.Server.HackAsync(threads: 1);";
        var write = await runtime.SendAsync(
            new WriteFileCommand("exit.cs", script),
            Actor.Terminal,
            TestCancellation);
        Assert.True(write.IsSuccess);
        await terminal.ExecuteAsync("run exit.cs", TestCancellation);
        await WaitForActiveOperationDurationAsync(runtime, TestCancellation, ScriptNotificationTimeout);

        var entries = await terminal.ExecuteAsync("exit", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.System, entry.Kind);
        Assert.Equal("Shutting down.", entry.Text);
        Assert.True(exitRequested);
        Assert.Empty(runtime.Current.Operations.Active);
    }

    [Fact]
    public async Task ExecuteAsync_Journal_WhenEmpty_ReturnsNoEntriesAndRejectsArguments()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var entries = await terminal.ExecuteAsync("journal", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.System, entry.Kind);
        Assert.Equal("No narrative entries.", entry.Text);

        var usage = await terminal.ExecuteAsync("journal extra", TestCancellation);
        Assert.Contains(usage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_Journal_ListsUnseenEntriesAndMarksThemSeen()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));
        var notification = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Narrative: ", StringComparison.Ordinal))
                notification.TrySetResult(entry);
        });

        var applied = await runtime.SendAsync(
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System,
            TestCancellation);
        Assert.True(applied.IsSuccess);

        const string expectedText =
            "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>.";
        var notified = await notification.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(TerminalEntryKind.System, notified.Kind);
        Assert.Equal($"Narrative: {expectedText}", notified.Text);
        Assert.False(Assert.Single(runtime.Current.Narrative.Entries).Seen);

        var firstJournal = await terminal.ExecuteAsync("journal", TestCancellation);
        var firstEntry = Assert.Single(firstJournal);
        Assert.Equal(TerminalEntryKind.Output, firstEntry.Kind);
        Assert.Equal($"[new] {expectedText}", firstEntry.Text);
        Assert.True(Assert.Single(runtime.Current.Narrative.Entries).Seen);

        var secondJournal = await terminal.ExecuteAsync("journal", TestCancellation);
        var secondEntry = Assert.Single(secondJournal);
        Assert.Equal(expectedText, secondEntry.Text);
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCommand_ReturnsError()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var entries = await terminal.ExecuteAsync("dance", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.Error, entry.Kind);
        Assert.Contains("Unknown command", entry.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_UnterminatedQuote_ReturnsError()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var entries = await terminal.ExecuteAsync("write \"unterminated", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.Error, entry.Kind);
        Assert.Contains("Unterminated quote", entry.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_WhenLocked_HelpOmitsConnectAndConnectActsUnknown()
    {
        using var runtime = CreateLockedRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var help = await terminal.ExecuteAsync("help", TestCancellation);
        var connect = await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        var usage = await terminal.ExecuteAsync("connect", TestCancellation);

        Assert.DoesNotContain(help, entry => entry.Text.Contains("connect <server>", StringComparison.Ordinal));
        var connectError = Assert.Single(connect);
        Assert.Equal(TerminalEntryKind.Error, connectError.Kind);
        Assert.Equal("Unknown command 'connect'. Type 'help' for available commands.", connectError.Text);
        var usageError = Assert.Single(usage);
        Assert.Equal(TerminalEntryKind.Error, usageError.Kind);
        Assert.Equal("Unknown command 'connect'. Type 'help' for available commands.", usageError.Text);
    }

    [Fact]
    public async Task ExecuteAsync_StatusWithLoopRules_UnlocksHostControlsAndScan()
    {
        using var runtime = CreateRuntime(TestSetup.Starter with
        {
            RandomSeed = 0,
            Mode = GameMode.Tutorial
        });
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var lockedScan = await terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(
            lockedScan,
            entry => entry.Kind == TerminalEntryKind.Error &&
                entry.Text.StartsWith("Unknown command 'scan'", StringComparison.Ordinal));

        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text.StartsWith("Money: ", StringComparison.Ordinal));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.Contains(UnlockIds.HostControls, runtime.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.NetworkScan, runtime.Current.Unlocks.Unlocked);
        var help = await terminal.ExecuteAsync("help", TestCancellation);
        Assert.Contains(help, entry => entry.Text.Contains("scan", StringComparison.Ordinal));
        Assert.Contains(help, entry => entry.Text.Contains("reset <mode> [--confirm]", StringComparison.Ordinal));
        var scan = await terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("Newly discovered", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_ScanConnectScanHome_UpdatesLocationAndShowsNeighbors()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var undiscovered = await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        Assert.Contains(undiscovered, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("not been discovered", StringComparison.Ordinal));

        var scan = await terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("campus-wifi, kiosk-04, mill-office, n00dles", StringComparison.Ordinal));
        Assert.Contains(scan, entry => entry.Text.Contains("Newly discovered", StringComparison.Ordinal));

        var connect = await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        Assert.Contains(connect, entry => entry.Text == "Connected to n00dles.");

        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Location: n00dles:/");

        var scanRemote = await terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scanRemote, entry => entry.Text.Contains("Newly discovered: foodnstuff", StringComparison.Ordinal));

        var home = await terminal.ExecuteAsync("home", TestCancellation);
        Assert.Contains(home, entry => entry.Text == "Returned to home.");

        var rejected = await terminal.ExecuteAsync("connect foodnstuff", TestCancellation);
        Assert.Contains(rejected, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("not directly connected", StringComparison.Ordinal));

        var usage = await terminal.ExecuteAsync("connect", TestCancellation);
        Assert.Contains(usage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_FileCommands_WorkWithRelativePathsAndQuotes()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var root = await terminal.ExecuteAsync("ls", TestCancellation);
        Assert.Contains(root, entry => entry.Text.Contains("notes/", StringComparison.Ordinal) && entry.Text.Contains("readme.txt", StringComparison.Ordinal));

        var cd = await terminal.ExecuteAsync("cd notes", TestCancellation);
        Assert.Contains(cd, entry => entry.Text == "Directory: /notes");

        var pwd = await terminal.ExecuteAsync("pwd", TestCancellation);
        Assert.Contains(pwd, entry => entry.Text == "/notes");

        var cat = await terminal.ExecuteAsync("cat boot.txt", TestCancellation);
        Assert.Contains(cat, entry => entry.Text.Contains("NB-0001 initialized", StringComparison.Ordinal));

        var write = await terminal.ExecuteAsync("write \"todo list.txt\" \"get some ram\"", TestCancellation);
        Assert.Contains(write, entry => entry.Text == "Wrote /notes/todo list.txt.");

        var read = await terminal.ExecuteAsync("cat \"todo list.txt\"", TestCancellation);
        Assert.Contains(read, entry => entry.Text == "get some ram");

        var mkdir = await terminal.ExecuteAsync("mkdir archive", TestCancellation);
        Assert.Contains(mkdir, entry => entry.Text == "Created directory /notes/archive.");

        var listing = await terminal.ExecuteAsync("ls", TestCancellation);
        Assert.Contains(listing, entry => entry.Text.Contains("archive/", StringComparison.Ordinal));

        var remove = await terminal.ExecuteAsync("rm archive", TestCancellation);
        Assert.Contains(remove, entry => entry.Text == "Deleted /notes/archive.");

        var missingParent = await terminal.ExecuteAsync("write missing/file.txt nope", TestCancellation);
        Assert.Contains(missingParent, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("does not exist", StringComparison.Ordinal));

        var nonEmpty = await terminal.ExecuteAsync("cd ..", TestCancellation);
        Assert.Contains(nonEmpty, entry => entry.Text == "Directory: /");

        var deleteNonEmpty = await terminal.ExecuteAsync("rm notes", TestCancellation);
        Assert.Contains(deleteNonEmpty, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("not empty", StringComparison.Ordinal));

        var recursive = await terminal.ExecuteAsync("rm -r notes", TestCancellation);
        Assert.Contains(recursive, entry => entry.Text == "Deleted /notes.");
    }

    [Fact]
    public async Task ExecuteAsync_FileTransfers_UseRelativePathsAndValidateArguments()
    {
        using var runtime = CreateRuntime();
        using var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("cd notes", TestCancellation);
        var copy = await terminal.ExecuteAsync("cp /readme.txt .", TestCancellation);
        Assert.Contains(copy, entry => entry.Text == "Copied to /notes/readme.txt.");
        var move = await terminal.ExecuteAsync("mv readme.txt renamed.txt", TestCancellation);
        Assert.Contains(move, entry => entry.Text == "Moved to /notes/renamed.txt.");
        var read = await terminal.ExecuteAsync("cat renamed.txt", TestCancellation);
        Assert.Contains(read, entry => entry.Text.Contains("NullByte starter node", StringComparison.Ordinal));
        var scp = await terminal.ExecuteAsync("scp renamed.txt boot.txt n00dles", TestCancellation);
        Assert.Contains(scp, entry => entry.Text.Contains("copied to n00dles", StringComparison.Ordinal));
        await terminal.ExecuteAsync("mkdir empty", TestCancellation);
        var remove = await terminal.ExecuteAsync("rmdir empty", TestCancellation);
        Assert.Contains(remove, entry => entry.Text == "Deleted directory /notes/empty.");
        var invalid = await terminal.ExecuteAsync("mv only-one", TestCancellation);
        Assert.Contains(invalid, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_HackCancelAndSimulationCommands_ReportCoreResults()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);

        var hack = terminal.ExecuteAsync("hack 2", TestCancellation);
        await WaitForActiveOperationDurationAsync(runtime, TestCancellation);
        Assert.False(hack.IsCompleted);

        var ops = await terminal.ExecuteAsync("ops", TestCancellation);
        Assert.Contains(ops, entry => entry.Text.Contains("#1 hack n00dles", StringComparison.Ordinal));

        var cancel = await terminal.ExecuteAsync("cancel 1", TestCancellation);
        Assert.Contains(cancel, entry => entry.Text == "Operation #1 canceled.");

        var canceledHack = await hack.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Contains(canceledHack, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Hack on n00dles canceled.");

        var cancelAgain = await terminal.ExecuteAsync("cancel 1", TestCancellation);
        Assert.Contains(cancelAgain, entry => entry.Kind == TerminalEntryKind.Error);

        var speed = await terminal.ExecuteAsync("speed 2", TestCancellation);
        Assert.Contains(speed, entry => entry.Text == "Simulation speed set to 2x.");

        var invalidSpeed = await terminal.ExecuteAsync("speed -1", TestCancellation);
        Assert.Contains(invalidSpeed, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("between 0.1 and 100", StringComparison.Ordinal));

        var pause = await terminal.ExecuteAsync("pause", TestCancellation);
        Assert.Contains(pause, entry => entry.Text == "Simulation paused.");

        var resume = await terminal.ExecuteAsync("resume", TestCancellation);
        Assert.Contains(resume, entry => entry.Text == "Simulation resumed.");
    }

    [Fact]
    public async Task ExecuteAsync_RunScript_StartsInBackgroundAndPublishesOutput()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));
        var started = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hello = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var skipped = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Running scripts/hello.cs (PID ", StringComparison.Ordinal))
                started.TrySetResult(entry);
            else if (entry.Text.StartsWith("Hello from home:", StringComparison.Ordinal))
                hello.TrySetResult(entry);
            else if (entry.Text.StartsWith("Hack skipped:", StringComparison.Ordinal))
                skipped.TrySetResult(entry);
        });

        var listing = await terminal.ExecuteAsync("ls scripts", TestCancellation);
        Assert.Contains(listing, entry => entry.Text.Contains("hello.cs", StringComparison.Ordinal));

        var entries = await terminal.ExecuteAsync("run scripts/hello.cs", TestCancellation);

        Assert.Empty(entries);
        var startedEntry = await started.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        Assert.Equal(TerminalEntryKind.System, startedEntry.Kind);
        Assert.EndsWith(").", startedEntry.Text, StringComparison.Ordinal);
        Assert.Equal("Hello from home: $0, hacking level 1.", (await hello.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation)).Text);
        Assert.Contains("Hack skipped:", (await skipped.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation)).Text, StringComparison.Ordinal);

        var missing = await terminal.ExecuteAsync("run scripts/missing.cs", TestCancellation);
        Assert.Contains(missing, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("not found", StringComparison.OrdinalIgnoreCase));

        var usage = await terminal.ExecuteAsync("run", TestCancellation);
        Assert.Contains(usage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_RunInvalidScript_ReturnsDiagnosticErrors()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var write = await terminal.ExecuteAsync("write bad.cs this is not valid C#;", TestCancellation);
        Assert.Contains(write, entry => entry.Text == "Wrote /bad.cs.");
        var run = await terminal.ExecuteAsync("run bad.cs", TestCancellation);

        Assert.Contains(run, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Compilation failed", StringComparison.Ordinal));
        Assert.Contains(run, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("bad.cs(1,", StringComparison.Ordinal) && entry.Text.Contains("CS", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_RunScriptHack_LeavesTerminalResponsiveWhileOperationWaits()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with
            {
                RandomSeed = 0,
                Mode = GameMode.Freeplay,
                Balance = TestSetup.Starter.Balance with { HackTimeMultiplier = 1 }
            },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        const string hackScript = """
            using NullByte.ScriptApi;

            nb.Print($"Hello: ${nb.Player.Money:0}.");

            var hack = await nb.Server.HackAsync(threads: 1);
            nb.Print($"Hacked {hack.Hostname} for ${hack.MoneyTransferred:0}.");
            """;
        var write = await runtime.SendAsync(
            new WriteFileCommand("hack.cs", hackScript),
            Actor.Terminal,
            TestCancellation);
        Assert.True(write.IsSuccess);

        var hello = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var hacked = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text == "Hello: $0.")
                hello.TrySetResult(entry);
            else if (entry.Text.StartsWith("Hacked n00dles for $", StringComparison.Ordinal))
                hacked.TrySetResult(entry);
        });
        var startedOperation = new TaskCompletionSource<TimeSpan>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                startedOperation.TrySetResult(view.Operations.Active[0].Duration);
        });

        var run = await terminal.ExecuteAsync("run hack.cs", TestCancellation);
        Assert.Empty(run);

        // The script is still waiting for its timed hack, so the terminal remains usable.
        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Location: n00dles:/");
        Assert.Equal("Hello: $0.", (await hello.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation)).Text);

        var duration = await startedOperation.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        fakeTime.Advance(duration + TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        await hacked.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        Assert.Empty(runtime.Current.Operations.Active);
    }

    [Fact]
    public async Task ExecuteAsync_Hack_WhenRejectedOrMalformed_ReturnsError()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));

        var invalid = await terminal.ExecuteAsync("hack many", TestCancellation);
        Assert.Contains(invalid, entry => entry.Kind == TerminalEntryKind.Error && entry.Text == "Threads must be an integer.");

        var usage = await terminal.ExecuteAsync("hack 1 2", TestCancellation);
        Assert.Contains(usage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Usage", StringComparison.Ordinal));

        var rejected = await terminal.ExecuteAsync("hack", TestCancellation);
        Assert.Contains(rejected, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("cannot be hacked", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_Hack_WaitsForTimedCompletionAndReturnsFormattedResult()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with
            {
                RandomSeed = 0,
                Mode = GameMode.Freeplay,
                Balance = TestSetup.Starter.Balance with { HackTimeMultiplier = 1 }
            },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        var terminal = new CommandTerminal(runtime, new ScriptRuntime(runtime));
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);

        var hack = terminal.ExecuteAsync("hack", TestCancellation);
        var duration = await WaitForActiveOperationDurationAsync(runtime, TestCancellation);
        Assert.False(hack.IsCompleted);

        fakeTime.Advance(duration + TimeSpan.FromMilliseconds(50));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        var entries = await hack.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.Output, entry.Kind);
        Assert.Contains("Hack complete on n00dles: stole $", entry.Text, StringComparison.Ordinal);
        Assert.Contains("XP", entry.Text, StringComparison.Ordinal);
        Assert.Empty(runtime.Current.Operations.Active);
    }

    private static async Task<TimeSpan> WaitForActiveOperationDurationAsync(
        IGame game,
        CancellationToken cancellationToken,
        TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(5));
        while (DateTime.UtcNow < deadline)
        {
            var active = game.Current.Operations.Active;
            if (!active.IsDefaultOrEmpty)
                return active[0].Duration;
            await Task.Delay(10, cancellationToken).ConfigureAwait(false);
        }
        throw new TimeoutException("The operation did not start.");
    }
}
