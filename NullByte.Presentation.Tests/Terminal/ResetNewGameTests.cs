using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using System.IO;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class ResetNewGameTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Reset_WarnsWithoutConfirmAndStartsWithChosenModeWithoutCarryingProgress()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var baseSetup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Balance = TestSetup.Starter.Balance with { StartingMoney = 1_000m }
        };
        GameRuntime CreateRuntime(GameMode mode, GameSnapshot? snapshot = null) => snapshot is null
            ? new GameRuntime(baseSetup with { Mode = mode }, StepOptions, time, TaskPoolScheduler.Default)
            : new GameRuntime(baseSetup with { Mode = mode }, StepOptions, snapshot, time, TaskPoolScheduler.Default);

        using var runtime = CreateRuntime(GameMode.Freeplay);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => CreateRuntime(snapshot.Mode, snapshot));
        using var scriptRuntime = new ScriptRuntime(session);
        var newGames = new NewGameService(session, scriptRuntime, saves, mode => CreateRuntime(mode));
        using var terminal = new CommandTerminal(session, scriptRuntime, saves, newGames: newGames);

        await session.SendAsync(new EarnMoneyCommand(500m, "test"), Actor.Terminal, TestCancellation);
        await session.SendAsync(new WriteFileCommand("old.txt", "old"), Actor.Terminal, TestCancellation);
        await saves.SaveAsync(session, "slot-1", TestCancellation);
        Assert.True(File.Exists(Path.Combine(directory.Path, "slot-1.json")));
        var before = session.Active;
        Assert.Equal(1_500m, session.Current.Player.Money);
        Assert.Equal(GameMode.Freeplay, session.Current.Mode);

        var missing = await terminal.ExecuteAsync("reset", TestCancellation);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(missing).Kind);
        Assert.Contains("Usage: reset", Assert.Single(missing).Text, StringComparison.Ordinal);
        var unknown = await terminal.ExecuteAsync("reset bogus --confirm", TestCancellation);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(unknown).Kind);
        var extra = await terminal.ExecuteAsync("reset tutorial --confirm extra", TestCancellation);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(extra).Kind);
        Assert.Same(before, session.Active);
        Assert.Equal(1_500m, session.Current.Player.Money);

        var warning = await terminal.ExecuteAsync("reset tutorial", TestCancellation);
        var warningEntry = Assert.Single(warning);
        Assert.Equal(TerminalEntryKind.System, warningEntry.Kind);
        Assert.Contains("unsaved progress", warningEntry.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("autosave will be overwritten", warningEntry.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("reset tutorial --confirm", warningEntry.Text, StringComparison.Ordinal);
        Assert.Same(before, session.Active);
        Assert.Equal(1_500m, session.Current.Player.Money);

        var freeplay = await terminal.ExecuteAsync("reset freeplay --confirm", TestCancellation);
        Assert.Equal("Started a new Freeplay game.", Assert.Single(freeplay).Text);
        Assert.NotSame(before, session.Active);
        Assert.Equal(GameMode.Freeplay, session.Current.Mode);
        Assert.Equal(1_000m, session.Current.Player.Money);
        Assert.Equal(
            TestSetup.Starter.Content.Unlocks.Select(unlock => unlock.Id).Order(StringComparer.Ordinal).ToArray(),
            session.Current.Unlocks.Unlocked.Order(StringComparer.Ordinal).ToArray());
        Assert.Empty(session.Current.Narrative.Entries);
        Assert.Null(await session.QueryAsync(new GetFileContentQuery("home", "old.txt"), TestCancellation));
        Assert.True(File.Exists(Path.Combine(directory.Path, "slot-1.json")));

        var tutorial = await terminal.ExecuteAsync("reset tutorial --confirm", TestCancellation);
        Assert.Equal("Started a new Tutorial game.", Assert.Single(tutorial).Text);
        Assert.Equal(GameMode.Tutorial, session.Current.Mode);
        Assert.Equal([UnlockIds.PlayerInspect], session.Current.Unlocks.Unlocked);
        Assert.Contains(
            session.Current.Narrative.Entries,
            entry => entry.DefinitionId == "system.initialization");
        Assert.Equal(1_000m, session.Current.Player.Money);

        var freshTutorialBefore = session.Active;
        var freshTutorialWarning = await terminal.ExecuteAsync("reset tutorial", TestCancellation);
        Assert.Contains("unsaved progress", Assert.Single(freshTutorialWarning).Text, StringComparison.OrdinalIgnoreCase);
        Assert.Same(freshTutorialBefore, session.Active);
        Assert.NotNull(terminal.Catalog.FindAvailable("reset"));
        Assert.Contains("reset", terminal.Catalog.GetCompletionCommandNames());
        var resetDescriptor = terminal.Catalog.FindAvailable("reset")!;
        Assert.Equal(
            ["freeplay", "tutorial"],
            await resetDescriptor.GetArgumentCandidatesAsync(
                new TerminalCompletionContext(session, saves),
                [],
                0,
                string.Empty,
                TestCancellation));
        Assert.Equal(
            ["--confirm"],
            await resetDescriptor.GetArgumentCandidatesAsync(
                new TerminalCompletionContext(session, saves),
                ["freeplay"],
                1,
                string.Empty,
                TestCancellation));
    }

    [Fact]
    public async Task Reset_CancelsRunningScriptsBeforeSwapping()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var baseSetup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Balance = TestSetup.Starter.Balance with
            {
                StartingMoney = 1_000m,
                HackTimeMultiplier = 10d
            }
        };
        GameRuntime CreateRuntime(GameMode mode) =>
            new(baseSetup with { Mode = mode }, StepOptions, time, TaskPoolScheduler.Default);
        using var runtime = CreateRuntime(GameMode.Freeplay);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => new GameRuntime(
            baseSetup with { Mode = snapshot.Mode },
            StepOptions,
            snapshot,
            time,
            TaskPoolScheduler.Default));
        using var scriptRuntime = new ScriptRuntime(session);
        var newGames = new NewGameService(session, scriptRuntime, saves, CreateRuntime);
        using var terminal = new CommandTerminal(session, scriptRuntime, saves, newGames: newGames);
        await terminal.ExecuteAsync("scan", TestCancellation);
        await terminal.ExecuteAsync("connect n00dles", TestCancellation);
        const string source = "using NullByte.ScriptApi; await nb.Server.HackAsync(threads: 1);";
        Assert.True((await session.SendAsync(
            new WriteFileCommand("hack.cs", source),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var canceled = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = terminal.Notifications
            .Where(entry => entry.Text.Contains("canceled", StringComparison.OrdinalIgnoreCase))
            .Subscribe(entry => canceled.TrySetResult(entry));
        Assert.Empty(await terminal.ExecuteAsync("run hack.cs", TestCancellation));
        await WaitForActiveOperationAsync(session, TestCancellation);

        var reset = await terminal.ExecuteAsync("reset tutorial --confirm", TestCancellation);

        Assert.Equal("Started a new Tutorial game.", Assert.Single(reset).Text);
        var canceledEntry = await canceled.Task.WaitAsync(TimeSpan.FromSeconds(10), TestCancellation);
        Assert.Contains("canceled", canceledEntry.Text, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(GameMode.Tutorial, session.Current.Mode);
        Assert.Empty(session.Current.Operations.Active);
    }

    [Fact]
    public async Task Reset_WhenRuntimeCreationFails_KeepsCurrentGameAndReportsError()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var baseSetup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Balance = TestSetup.Starter.Balance with { StartingMoney = 1_000m }
        };
        using var runtime = new GameRuntime(
            baseSetup with { Mode = GameMode.Freeplay },
            StepOptions,
            time,
            TaskPoolScheduler.Default);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(
            directory.Path,
            snapshot => throw new InvalidOperationException("No snapshot restore."));
        using var scriptRuntime = new ScriptRuntime(session);
        var newGames = new NewGameService(
            session,
            scriptRuntime,
            saves,
            _ => throw new InvalidOperationException("Runtime creation failed."));
        using var terminal = new CommandTerminal(session, scriptRuntime, saves, newGames: newGames);
        await session.SendAsync(new EarnMoneyCommand(50m), Actor.Terminal, TestCancellation);
        var current = session.Active;

        var result = await terminal.ExecuteAsync("reset tutorial --confirm", TestCancellation);

        var error = Assert.Single(result);
        Assert.Equal(TerminalEntryKind.Error, error.Kind);
        Assert.Contains("Runtime creation failed.", error.Text, StringComparison.Ordinal);
        Assert.Same(current, session.Active);
        Assert.Equal(1_050m, session.Current.Player.Money);
    }

    [Fact]
    public async Task NewGame_ClearsTerminalTranscriptAndKeepsResetConfirmation()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var baseSetup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Balance = TestSetup.Starter.Balance with { StartingMoney = 1_000m }
        };
        GameRuntime CreateRuntime(GameMode mode) =>
            new(baseSetup with { Mode = mode }, StepOptions, time, TaskPoolScheduler.Default);
        using var runtime = CreateRuntime(GameMode.Freeplay);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => CreateRuntime(snapshot.Mode));
        using var scriptRuntime = new ScriptRuntime(session);
        var newGames = new NewGameService(session, scriptRuntime, saves, CreateRuntime);
        using var terminal = new CommandTerminal(session, scriptRuntime, saves, newGames: newGames);
        using var viewModel = new TerminalViewModel(
            session,
            terminal,
            new ImmediateDispatcher(),
            terminal.Catalog,
            new TerminalCompletionContext(session, saves),
            newGames);
        viewModel.Input = "status";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Contains(viewModel.Lines, line => line.Text.StartsWith("Money:", StringComparison.Ordinal));

        viewModel.Input = "reset tutorial --confirm";
        await viewModel.SubmitCommand.ExecuteAsync(null);

        var confirmation = Assert.Single(viewModel.Lines);
        Assert.Equal("Started a new Tutorial game.", confirmation.Text);

        viewModel.Input = "status";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.True(viewModel.Lines.Count > 1);

        var result = await newGames.StartNewGameAsync(GameMode.Freeplay, TestCancellation);

        Assert.True(result.IsSuccess);
        Assert.Empty(viewModel.Lines);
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
        await active.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
    }
}
