using System.Reactive.Concurrency;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;

namespace NullByte.Presentation.Tests;

public sealed class CommandTerminalTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static GameRuntime CreateRuntime() => new(
        GameSetup.Starter with { RandomSeed = 0 },
        new GameLoopOptions
        {
            FixedStep = TimeSpan.FromHours(1),
            MaxStepsPerIteration = 1,
            MaxBatchSize = 32
        });

    [Fact]
    public async Task ExecuteAsync_Help_ListsAvailableCommands()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime);

        var entries = await terminal.ExecuteAsync("help", TestCancellation);

        Assert.NotEmpty(entries);
        Assert.Contains(entries, entry => entry.Text.Contains("scan", StringComparison.Ordinal));
        Assert.Contains(entries, entry => entry.Text.Contains("hack", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ExecuteAsync_UnknownCommand_ReturnsError()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime);

        var entries = await terminal.ExecuteAsync("dance", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.Error, entry.Kind);
        Assert.Contains("Unknown command", entry.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_UnterminatedQuote_ReturnsError()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime);

        var entries = await terminal.ExecuteAsync("write \"unterminated", TestCancellation);

        var entry = Assert.Single(entries);
        Assert.Equal(TerminalEntryKind.Error, entry.Kind);
        Assert.Contains("Unterminated quote", entry.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_ScanConnectScanHome_UpdatesLocationAndShowsNeighbors()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime);

        var undiscovered = await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        Assert.Contains(undiscovered, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("not been discovered", StringComparison.Ordinal));

        var scan = await terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("campus-wifi, kiosk-04, n00dles", StringComparison.Ordinal));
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
        var terminal = new CommandTerminal(runtime);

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
    public async Task ExecuteAsync_HackCancelAndSimulationCommands_ReportCoreResults()
    {
        using var runtime = CreateRuntime();
        var terminal = new CommandTerminal(runtime);
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);

        var hack = await terminal.ExecuteAsync("hack 2", TestCancellation);
        Assert.Contains(hack, entry => entry.Text.Contains("Operation #1 started: hack n00dles", StringComparison.Ordinal));

        var ops = await terminal.ExecuteAsync("ops", TestCancellation);
        Assert.Contains(ops, entry => entry.Text.Contains("#1 hack n00dles", StringComparison.Ordinal));

        var cancel = await terminal.ExecuteAsync("cancel 1", TestCancellation);
        Assert.Contains(cancel, entry => entry.Text == "Operation #1 canceled.");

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
    public async Task Notifications_WhenHackCompletes_FormatsCompletionMessage()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            GameSetup.Starter with { RandomSeed = 0 },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        var terminal = new CommandTerminal(runtime);
        var notification = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = terminal.Notifications.Subscribe(entry => notification.TrySetResult(entry));

        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        var started = await terminal.ExecuteAsync("hack", TestCancellation);
        Assert.Contains(started, entry => entry.Text.Contains("Operation #1 started", StringComparison.Ordinal));

        fakeTime.Advance(TimeSpan.FromSeconds(10));
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        var entry = await notification.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(TerminalEntryKind.Output, entry.Kind);
        Assert.Contains("Hack complete on n00dles: stole $", entry.Text, StringComparison.Ordinal);
        Assert.Contains("XP", entry.Text, StringComparison.Ordinal);
        Assert.Empty(runtime.Current.Operations.Active);
    }
}
