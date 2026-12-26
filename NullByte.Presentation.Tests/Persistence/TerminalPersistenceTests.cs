using NullByte.Core.Gameplay;
using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using System.IO;
using System.Reactive.Concurrency;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class TerminalPersistenceTests
{
    private static readonly GameLoopOptions LoopOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 1,
        MaxBatchSize = 32
    };

    private const string WaitForHackScript = """
        using NullByte.ScriptApi;

        var player = await nb.GetPlayerAsync();
        nb.Print($"Script waiting on {player.CurrentServer}.");
        var hack = await nb.HackAsync(1);
        nb.Print($"Script completed {hack.TargetHostname}.");
        """;

    private static readonly TimeSpan ScriptNotificationTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecuteAsync_SaveAndLoad_RestoresStateAcrossSessionReplacement()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var runtime = CreateRuntime(time);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);
        var views = new System.Collections.Concurrent.ConcurrentQueue<GameView>();
        using var subscription = session.Views.Subscribe(views.Enqueue);

        var help = await terminal.ExecuteAsync("help", TestCancellation);
        Assert.Contains(help, entry => entry.Text.Contains("save [slot]", StringComparison.Ordinal));
        Assert.Contains(help, entry => entry.Text.Contains("load [slot]", StringComparison.Ordinal));

        await ExecuteAndAssert(terminal, "scan");
        await ExecuteAndAssert(terminal, "connect n00dles");
        await ExecuteAndAssert(terminal, "mkdir notes");
        await ExecuteAndAssert(terminal, "write notes/a.txt alpha");
        await ExecuteAndAssert(terminal, "cd notes");
        await session.SendAsync(new EarnMoneyCommand(42m), Actor.Terminal, TestCancellation);
        var applied = await session.SendAsync(
            new ApplyRuleCommand(
                EventRules.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System,
            TestCancellation);
        Assert.True(applied.IsSuccess);
        await ExecuteAndAssert(terminal, "journal");
        await ExecuteAndAssert(terminal, "speed 2");
        await ExecuteAndAssert(terminal, "pause");

        var saved = await terminal.ExecuteAsync("save slot-1", TestCancellation);
        Assert.Contains(saved, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Saved slot 'slot-1'.");
        Assert.True(File.Exists(Path.Combine(directory.Path, "slot-1.json")));

        await ExecuteAndAssert(terminal, "home");
        await ExecuteAndAssert(terminal, "write extra.txt nope");
        await session.SendAsync(new EarnMoneyCommand(99m), Actor.Terminal, TestCancellation);

        var oldRuntime = Assert.IsType<GameRuntime>(session.Active);
        var loaded = await terminal.ExecuteAsync("load slot-1", TestCancellation);

        Assert.Contains(loaded, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Loaded slot 'slot-1'.");
        Assert.NotSame(oldRuntime, session.Active);
        Assert.IsType<GameRuntime>(session.Active);
        await Assert.ThrowsAsync<ObjectDisposedException>(() => oldRuntime.QueryAsync(new GetMoneyQuery(), TestCancellation));
        Assert.Contains(views, view => view.Player.Money == 42m && view.Player.CurrentServer == "n00dles");
        Assert.True(session.Clock.IsPaused);
        Assert.Equal(2d, session.Clock.Speed);

        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Money: $42.00");
        Assert.Contains(status, entry => entry.Text == "Location: n00dles:/notes");
        Assert.Contains(status, entry => entry.Text == "Active operations: 0");

        var pwd = await terminal.ExecuteAsync("pwd", TestCancellation);
        Assert.Contains(pwd, entry => entry.Text == "/notes");
        var file = await terminal.ExecuteAsync("cat a.txt", TestCancellation);
        Assert.Contains(file, entry => entry.Text == "alpha");

        var journal = await terminal.ExecuteAsync("journal", TestCancellation);
        Assert.Contains(
            journal,
            entry => entry.Text == "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>.");

        var ops = await terminal.ExecuteAsync("ops", TestCancellation);
        Assert.Contains(ops, entry => entry.Text == "No active operations.");

        await ExecuteAndAssert(terminal, "home");
        var extra = await terminal.ExecuteAsync("cat extra.txt", TestCancellation);
        Assert.Contains(extra, entry => entry.Kind == TerminalEntryKind.Error);
    }

    [Fact]
    public async Task ExecuteAsync_SaveAndLoad_DefaultSlotAndUsageErrors()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var session = new GameSession(CreateRuntime(time));
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);

        var saved = await terminal.ExecuteAsync("save", TestCancellation);
        Assert.Contains(saved, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Saved slot 'default'.");
        Assert.True(File.Exists(Path.Combine(directory.Path, "default.json")));

        var loaded = await terminal.ExecuteAsync("load", TestCancellation);
        Assert.Contains(loaded, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Loaded slot 'default'.");

        var saveUsage = await terminal.ExecuteAsync("save one two", TestCancellation);
        Assert.Contains(saveUsage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text == "Usage: save [slot]");
        var loadUsage = await terminal.ExecuteAsync("load one two", TestCancellation);
        Assert.Contains(loadUsage, entry => entry.Kind == TerminalEntryKind.Error && entry.Text == "Usage: load [slot]");

        var invalidSave = await terminal.ExecuteAsync("save ../escape", TestCancellation);
        Assert.Contains(invalidSave, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Invalid save slot", StringComparison.Ordinal));
        Assert.False(File.Exists(Path.Combine(directory.Path, "escape.json")));

        var invalidLoad = await terminal.ExecuteAsync("load bad!", TestCancellation);
        Assert.Contains(invalidLoad, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("Invalid save slot", StringComparison.Ordinal));

        var reservedSave = await terminal.ExecuteAsync("save autosave", TestCancellation);
        Assert.Contains(
            reservedSave,
            entry => entry.Kind == TerminalEntryKind.Error &&
                entry.Text == "Save slot 'autosave' is reserved for automatic saves.");
        Assert.False(File.Exists(Path.Combine(directory.Path, "autosave.json")));
    }

    [Fact]
    public async Task ExecuteAsync_LoadFailures_LeaveCurrentRuntimeUnchanged()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var session = new GameSession(CreateRuntime(time));
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);
        await ExecuteAndAssert(terminal, "scan");
        await ExecuteAndAssert(terminal, "connect n00dles");
        await session.SendAsync(new EarnMoneyCommand(42m), Actor.Terminal, TestCancellation);
        var current = session.Active;

        var missing = await terminal.ExecuteAsync("load missing", TestCancellation);
        Assert.Contains(missing, entry => entry.Kind == TerminalEntryKind.Error && entry.Text == "Save slot 'missing' was not found.");
        Assert.Same(current, session.Active);
        Assert.Equal(42m, session.Current.Player.Money);

        await File.WriteAllTextAsync(Path.Combine(directory.Path, "malformed.json"), "not json", TestCancellation);
        var malformed = await terminal.ExecuteAsync("load malformed", TestCancellation);
        Assert.Contains(malformed, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.StartsWith("Load failed:", StringComparison.Ordinal));
        Assert.Same(current, session.Active);

        await File.WriteAllTextAsync(Path.Combine(directory.Path, "old.json"), """{"version":1}""", TestCancellation);
        var oldVersion = await terminal.ExecuteAsync("load old", TestCancellation);
        Assert.Contains(oldVersion, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("version 1", StringComparison.OrdinalIgnoreCase));
        Assert.Same(current, session.Active);

        await File.WriteAllTextAsync(Path.Combine(directory.Path, "old-v2.json"), """{"version":2}""", TestCancellation);
        var oldVersionTwo = await terminal.ExecuteAsync("load old-v2", TestCancellation);
        Assert.Contains(oldVersionTwo, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.Contains("version 2", StringComparison.OrdinalIgnoreCase));
        Assert.Same(current, session.Active);

        await File.WriteAllTextAsync(Path.Combine(directory.Path, "shape.json"), """{"version":5}""", TestCancellation);
        var shape = await terminal.ExecuteAsync("load shape", TestCancellation);
        Assert.Contains(shape, entry => entry.Kind == TerminalEntryKind.Error && entry.Text.StartsWith("Load failed:", StringComparison.Ordinal));
        Assert.Same(current, session.Active);

        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Money: $42.00");
        Assert.Contains(status, entry => entry.Text == "Location: n00dles:/");
    }

    [Fact]
    public async Task ExecuteAsync_SaveDuringActiveOperation_LoadStartsWithNoOperations()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var session = new GameSession(CreateRuntime(time));
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);
        await ExecuteAndAssert(terminal, "scan");
        await ExecuteAndAssert(terminal, "connect n00dles");
        var hack = await session.SendAsync(new HackCommand(), Actor.Terminal, TestCancellation);
        Assert.True(hack.IsSuccess);
        Assert.NotEmpty(session.Current.Operations.Active);

        var saved = await terminal.ExecuteAsync("save active", TestCancellation);
        Assert.Contains(saved, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Saved slot 'active'.");

        var loaded = await terminal.ExecuteAsync("load active", TestCancellation);
        Assert.Contains(loaded, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Loaded slot 'active'.");

        Assert.Empty(session.Current.Operations.Active);
        var ops = await terminal.ExecuteAsync("ops", TestCancellation);
        Assert.Contains(ops, entry => entry.Text == "No active operations.");
        var status = await terminal.ExecuteAsync("status", TestCancellation);
        Assert.Contains(status, entry => entry.Text == "Active operations: 0");
    }

    [Fact]
    public async Task ExecuteAsync_FailedLoadWithActiveScript_LeavesScriptAndOperationRunning()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var session = new GameSession(CreateRuntime(time));
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);
        await ExecuteAndAssert(terminal, "save clean");
        await ExecuteAndAssert(terminal, "scan");
        await ExecuteAndAssert(terminal, "connect n00dles");

        var write = await session.SendAsync(
            new WriteFileCommand("wait.cs", WaitForHackScript),
            Actor.Terminal,
            TestCancellation);
        Assert.True(write.IsSuccess);
        var waiting = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Script waiting on", StringComparison.Ordinal))
                waiting.TrySetResult(entry);
            else if (entry.Text.StartsWith("Script script-", StringComparison.Ordinal) &&
                entry.Text.EndsWith("canceled.", StringComparison.Ordinal))
            {
                canceled.TrySetResult(entry);
            }
            else if (entry.Text.StartsWith("Script completed", StringComparison.Ordinal))
            {
                completed.TrySetResult(entry);
            }
        });

        var run = await terminal.ExecuteAsync("run wait.cs", TestCancellation);
        Assert.Empty(run);
        await waiting.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        await WaitForActiveOperationAsync(session, TestCancellation);
        var activeRuntime = session.Active;
        Assert.NotEmpty(session.Current.Operations.Active);

        var failed = await terminal.ExecuteAsync("load missing", TestCancellation);
        Assert.Contains(
            failed,
            entry => entry.Kind == TerminalEntryKind.Error && entry.Text == "Save slot 'missing' was not found.");
        Assert.Same(activeRuntime, session.Active);
        Assert.NotEmpty(session.Current.Operations.Active);
        Assert.False(canceled.Task.IsCompleted);
        Assert.NotEmpty(session.Current.Operations.Active);

        var loaded = await terminal.ExecuteAsync("load clean", TestCancellation);
        Assert.Contains(loaded, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Loaded slot 'clean'.");
        Assert.NotSame(activeRuntime, session.Active);
        Assert.True(canceled.Task.IsCompletedSuccessfully);
        Assert.True(completed.Task.IsCompleted == false);
        Assert.Empty(session.Current.Operations.Active);
    }

    [Fact]
    public async Task ExecuteAsync_Load_CancelsInFlightScriptWithoutReceivingReplacementEvents()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var session = new GameSession(CreateRuntime(time));
        RecordingGame? replacement = null;
        var saves = new SaveGameService(directory.Path, snapshot =>
        {
            var game = new RecordingGame(CreateRestoredRuntime(time, snapshot));
            replacement = game;
            return game;
        });
        using var terminal = new CommandTerminal(session, new ScriptHost(session), saves);
        await ExecuteAndAssert(terminal, "save clean");
        await ExecuteAndAssert(terminal, "scan");
        await ExecuteAndAssert(terminal, "connect n00dles");

        var write = await session.SendAsync(
            new WriteFileCommand("wait.cs", WaitForHackScript),
            Actor.Terminal,
            TestCancellation);
        Assert.True(write.IsSuccess);
        var waiting = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var canceled = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completed = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Script waiting on", StringComparison.Ordinal))
                waiting.TrySetResult(entry);
            else if (entry.Text.StartsWith("Script script-", StringComparison.Ordinal) &&
                entry.Text.EndsWith("canceled.", StringComparison.Ordinal))
            {
                canceled.TrySetResult(entry);
            }
            else if (entry.Text.StartsWith("Script completed", StringComparison.Ordinal))
            {
                completed.TrySetResult(entry);
            }
        });

        var run = await terminal.ExecuteAsync("run wait.cs", TestCancellation);
        Assert.Empty(run);
        await waiting.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        await WaitForActiveOperationAsync(session, TestCancellation);
        Assert.NotEmpty(session.Current.Operations.Active);

        var oldRuntime = session.Active;
        var loaded = await terminal.ExecuteAsync("load clean", TestCancellation);
        Assert.Contains(loaded, entry => entry.Kind == TerminalEntryKind.System && entry.Text == "Loaded slot 'clean'.");
        Assert.NotSame(oldRuntime, session.Active);
        var loadedReplacement = Assert.IsType<RecordingGame>(replacement);
        await canceled.Task.WaitAsync(ScriptNotificationTimeout, TestCancellation);
        Assert.True(completed.Task.IsCompleted == false);
        Assert.Empty(loadedReplacement.Commands);
        Assert.Empty(session.Current.Operations.Active);
        Assert.Empty(session.Current.Narrative.Entries);
    }

    private static async Task ExecuteAndAssert(CommandTerminal terminal, string input)
    {
        var entries = await terminal.ExecuteAsync(input, TestCancellation);
        Assert.DoesNotContain(entries, entry => entry.Kind == TerminalEntryKind.Error);
    }

    private static async Task WaitForActiveOperationAsync(IGame game, CancellationToken cancellationToken)
    {
        var active = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                active.TrySetResult();
        });
        if (!game.Current.Operations.Active.IsDefaultOrEmpty)
            active.TrySetResult();
        await active.Task.WaitAsync(ScriptNotificationTimeout, cancellationToken);
    }

    private static GameRuntime CreateRuntime(FakeTimeProvider time) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Freeplay },
        LoopOptions,
        time,
        TaskPoolScheduler.Default);

    private static GameRuntime CreateRestoredRuntime(FakeTimeProvider time, GameSnapshot snapshot) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = ProgressionMode.Freeplay },
        LoopOptions,
        snapshot,
        time,
        TaskPoolScheduler.Default);

    private sealed class RecordingGame(IGame inner) : IGame, IDisposable
    {
        public System.Collections.Concurrent.ConcurrentQueue<Type> Commands { get; } = new();

        public GameView Current => inner.Current;

        public IObservable<GameView> Views => inner.Views;

        public IObservable<GameEvent> Events => inner.Events;

        public GameClock Clock => inner.Clock;

        public Task<CommandResult<TResult>> SendAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default)
        {
            Commands.Enqueue(command.GetType());
            return inner.SendAsync(command, actor, cancellationToken);
        }

        public Task<TResult> QueryAsync<TResult>(
            IQuery<TResult> query,
            CancellationToken cancellationToken = default) =>
            inner.QueryAsync(query, cancellationToken);

        public void Dispose()
        {
            if (inner is IDisposable disposable)
                disposable.Dispose();
        }
    }
}
