using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class FactionAugmentationCommandsTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecuteAsync_Factions_ListInfoJoinAndWork_UpdateStateAndActivity()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        var list = await host.Terminal.ExecuteAsync("factions", TestCancellation);
        var info = await host.Terminal.ExecuteAsync("factions info test-lab", TestCancellation);
        var join = await host.Terminal.ExecuteAsync("factions join \"Test Lab\"", TestCancellation);
        var work = await host.Terminal.ExecuteAsync("factions work test-lab", TestCancellation);
        var activity = await host.Terminal.ExecuteAsync("activity", TestCancellation);
        var badWork = await host.Terminal.ExecuteAsync("factions work test-lab field", TestCancellation);
        var usage = await host.Terminal.ExecuteAsync("factions info", TestCancellation);
        var unknown = await host.Terminal.ExecuteAsync("factions join missing", TestCancellation);

        Assert.Contains(list, entry => entry.Text == "    Test Lab (test-lab)" && entry.Kind == TerminalEntryKind.Output);
        Assert.Contains(info, entry => entry.Text == "Test Lab (test-lab)");
        Assert.Contains(info, entry => entry.Text == "Work: hacking");
        Assert.Contains(info, entry => entry.Text == "Status: Invitation received");
        Assert.Equal("Joined Test Lab.", Assert.Single(join).Text);
        Assert.Equal("Started hacking work for Test Lab.", Assert.Single(work).Text);
        Assert.NotNull(host.Game.Current.Activity);
        Assert.Equal(ActivityKind.FactionWork, host.Game.Current.Activity!.Kind);
        Assert.Equal(GameContent.TestLabFactionId, host.Game.Current.Activity.FactionId);
        Assert.Equal(FactionWorkKind.Hacking, host.Game.Current.Activity.WorkKind);
        Assert.Equal(ActivityMode.Focused, host.Game.Current.Activity.Mode);
        Assert.Equal("Active faction work: hacking for Test Lab", activity[0].Text);
        Assert.Equal("Mode: Focused", activity[1].Text);
        Assert.StartsWith("Elapsed: 00:00 | Reputation: 0 | Hacking XP: 0", activity[2].Text);
        Assert.Equal("Only hacking work is available.", Assert.Single(badWork).Text);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(badWork).Kind);
        Assert.Equal("Usage: factions info <faction>", Assert.Single(usage).Text);
        Assert.Equal("Unknown faction: 'missing'.", Assert.Single(unknown).Text);
    }

    [Fact]
    public async Task ExecuteAsync_Augmentations_BuyAndInstall_UpdatesStateAndStartsNewRun()
    {
        var setup = GameSetup.Starter with
        {
            Balance = BalanceConfig.Default with
            {
                FactionWorkReputationPerSecond = 200d,
                FactionReputationSkillDivisor = 1d
            }
        };
        using var host = TerminalTestHost.Create(loopOptions: StepOptions, setup: setup);
        Assert.True((await host.Game.SendAsync(
            new EarnMoneyCommand(5_000m, "test"),
            Actor.System,
            TestCancellation)).IsSuccess);

        var lockedList = await host.Terminal.ExecuteAsync("augmentations", TestCancellation);
        await host.Terminal.ExecuteAsync("factions join test-lab", TestCancellation);
        Assert.True((await host.Game.SendAsync(
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Background),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        host.Time.Advance(TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        Assert.True((await host.Game.SendAsync(
            new StopActivityCommand(),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var listed = await host.Terminal.ExecuteAsync("augmentations", TestCancellation);
        var bought = await host.Terminal.ExecuteAsync("augmentations buy test-augmentation", TestCancellation);
        var queued = await host.Terminal.ExecuteAsync("augmentations", TestCancellation);
        var install = await host.Terminal.ExecuteAsync("install", TestCancellation);
        var installAgain = await host.Terminal.ExecuteAsync("install", TestCancellation);
        var usage = await host.Terminal.ExecuteAsync("augmentations missing", TestCancellation);
        var buyUsage = await host.Terminal.ExecuteAsync("augmentations buy", TestCancellation);

        Assert.Contains(lockedList, entry => entry.Text.Contains("join a selling faction", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("Test Augmentation (test-augmentation)", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("available", StringComparison.Ordinal));
        Assert.Equal(
            "Bought Test Augmentation for $1,000. It takes effect when augmentations are installed.",
            Assert.Single(bought).Text);
        Assert.Contains(queued, entry => entry.Text == "  Test Augmentation");
        Assert.Equal("Installed Test Augmentation.", install[0].Text);
        Assert.Equal("A new run has started.", install[1].Text);
        Assert.Equal(0m, host.Game.Current.Player.Money);
        Assert.Null(host.Game.Current.Activity);
        var catalog = await host.Game.QueryAsync(new GetAugmentationCatalogQuery(), TestCancellation);
        Assert.Equal([new InstalledAugmentationView(GameContent.TestAugmentationId, 1)], catalog.Installed);
        Assert.Empty(catalog.Queued);
        Assert.Equal("No augmentations are queued for installation.", Assert.Single(installAgain).Text);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(installAgain).Kind);
        Assert.Equal("Usage: augmentations [buy <augmentation> [faction]]", Assert.Single(usage).Text);
        Assert.Equal("Usage: augmentations buy <augmentation> [faction]", Assert.Single(buyUsage).Text);
    }

    [Fact]
    public async Task ExecuteAsync_Install_CancelsAndAwaitsActiveScriptOperations()
    {
        var setup = GameSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.RemoteConnect],
            Balance = BalanceConfig.Default with
            {
                FactionWorkReputationPerSecond = 200d,
                FactionReputationSkillDivisor = 1d
            }
        };
        using var host = TerminalTestHost.Create(loopOptions: StepOptions, setup: setup);
        Assert.True((await host.Game.SendAsync(
            new EarnMoneyCommand(5_000m, "test"),
            Actor.System,
            TestCancellation)).IsSuccess);
        await host.Terminal.ExecuteAsync("factions join test-lab", TestCancellation);
        Assert.True((await host.Game.SendAsync(
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Background),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        host.Time.Advance(TimeSpan.FromMilliseconds(50));
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        await host.Terminal.ExecuteAsync("stop", TestCancellation);
        await host.Terminal.ExecuteAsync("augmentations buy test-augmentation", TestCancellation);
        await host.Terminal.ExecuteAsync("scan", TestCancellation);
        await host.Terminal.ExecuteAsync("connect n00dles", TestCancellation);

        const string script = """
            using NullByte.ScriptApi;
            await nb.HackAsync(1);
            """;
        Assert.True((await host.Game.SendAsync(
            new WriteFileCommand("hack.cs", script),
            Actor.Terminal,
            TestCancellation)).IsSuccess);

        var scriptFinished = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = host.Terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Script ", StringComparison.Ordinal) &&
                (entry.Text.EndsWith(" canceled.", StringComparison.Ordinal) ||
                 entry.Text.Contains(" failed:", StringComparison.Ordinal)))
            {
                scriptFinished.TrySetResult(entry);
            }
        });
        var activeOperation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var views = host.Game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                activeOperation.TrySetResult();
        });
        if (!host.Game.Current.Operations.Active.IsDefaultOrEmpty)
            activeOperation.TrySetResult();

        await host.Terminal.ExecuteAsync("run hack.cs", TestCancellation);
        await activeOperation.Task.WaitAsync(TimeSpan.FromSeconds(30), TestCancellation);

        var install = await host.Terminal.ExecuteAsync("install", TestCancellation);

        Assert.True(scriptFinished.Task.IsCompletedSuccessfully);
        var finished = await scriptFinished.Task.WaitAsync(TimeSpan.FromSeconds(30), TestCancellation);
        Assert.Equal("Script script-1 canceled.", finished.Text);
        Assert.Equal("Installed Test Augmentation.", install[0].Text);
        Assert.Equal("A new run has started.", install[1].Text);
        Assert.Empty(host.Game.Current.Operations.Active);
    }

    [Fact]
    public async Task ExecuteAsync_Install_WhenNothingQueued_DoesNotCancelActiveScriptOperations()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);
        await host.Terminal.ExecuteAsync("scan", TestCancellation);
        await host.Terminal.ExecuteAsync("connect n00dles", TestCancellation);

        const string script = """
            using NullByte.ScriptApi;
            await nb.HackAsync(1);
            """;
        Assert.True((await host.Game.SendAsync(
            new WriteFileCommand("hack.cs", script),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var scriptNotification = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = host.Terminal.Notifications.Subscribe(entry =>
        {
            if (entry.Text.StartsWith("Script ", StringComparison.Ordinal) &&
                (entry.Text.EndsWith(" canceled.", StringComparison.Ordinal) ||
                 entry.Text.Contains(" failed:", StringComparison.Ordinal)))
            {
                scriptNotification.TrySetResult(entry);
            }
        });
        var activeOperation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var views = host.Game.Views.Subscribe(view =>
        {
            if (!view.Operations.Active.IsDefaultOrEmpty)
                activeOperation.TrySetResult();
        });

        await host.Terminal.ExecuteAsync("run hack.cs", TestCancellation);
        await activeOperation.Task.WaitAsync(TimeSpan.FromSeconds(30), TestCancellation);

        var install = await host.Terminal.ExecuteAsync("install", TestCancellation);

        Assert.Equal(TerminalEntryKind.Error, Assert.Single(install).Kind);
        Assert.Equal("No augmentations are queued for installation.", Assert.Single(install).Text);
        Assert.False(scriptNotification.Task.IsCompleted);
        Assert.NotEmpty(host.Game.Current.Operations.Active);
        await host.Terminal.ExecuteAsync("exit", TestCancellation);
        var finished = await scriptNotification.Task.WaitAsync(TimeSpan.FromSeconds(30), TestCancellation);
        Assert.Equal("Script script-1 canceled.", finished.Text);
    }

    [Fact]
    public void TerminalFormat_Notification_MapsFactionInvitedToSystemEntry()
    {
        var entry = TerminalFormat.Notification(new FactionInvited(GameContent.GhostlineFactionId));

        Assert.NotNull(entry);
        Assert.Equal(TerminalEntryKind.System, entry!.Kind);
        Assert.Equal("Faction invitation received: ghostline.", entry.Text);
    }

    [Fact]
    public async Task ArgumentCompletion_Factions_ReturnsSubcommandsAndFactionIdsByState()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        Assert.Equal(["info", "join", "work"], await CandidatesAsync(host, "factions"));
        Assert.Equal(["test-lab"], await CandidatesAsync(host, "factions", 1, "", "join"));
        Assert.Empty(await CandidatesAsync(host, "factions", 1, "", "work"));
        Assert.Contains("ghostline", await CandidatesAsync(host, "factions", 1, "", "info"));

        await host.Terminal.ExecuteAsync("factions join test-lab", TestCancellation);

        Assert.Empty(await CandidatesAsync(host, "factions", 1, "", "join"));
        Assert.Equal(["test-lab"], await CandidatesAsync(host, "factions", 1, "", "work"));
        Assert.Equal(["hacking"], await CandidatesAsync(host, "factions", 2, "", "work", "test-lab"));
    }

    [Fact]
    public async Task ArgumentCompletion_Augmentations_ReturnsSubcommandOffersAndJoinedFactions()
    {
        using var host = TerminalTestHost.Create(loopOptions: StepOptions);

        Assert.Equal(["buy"], await CandidatesAsync(host, "augmentations"));
        var offers = await CandidatesAsync(host, "augmentations", 1, "", "buy");
        Assert.Contains(GameContent.TestAugmentationId, offers);
        Assert.Contains(GameContent.NeurofluxGovernorAugmentationId, offers);
        Assert.Empty(await CandidatesAsync(host, "augmentations", 2, "", "buy", GameContent.TestAugmentationId));

        await host.Terminal.ExecuteAsync("factions join test-lab", TestCancellation);

        Assert.Equal(
            ["test-lab"],
            await CandidatesAsync(host, "augmentations", 2, "", "buy", GameContent.TestAugmentationId));
    }

    private static async Task<IReadOnlyList<string>> CandidatesAsync(
        TerminalTestHost host,
        string command,
        int argumentIndex = 0,
        string token = "",
        params string[] preceding)
    {
        var descriptor = host.Catalog.FindAvailable(command);
        Assert.NotNull(descriptor);
        return await descriptor.GetArgumentCandidatesAsync(
            host.Context,
            preceding,
            argumentIndex,
            token,
            TestCancellation);
    }
}
