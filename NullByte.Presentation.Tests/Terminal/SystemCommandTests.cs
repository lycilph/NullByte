using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Presentation.ViewModels;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class SystemCommandTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ClearCommand_WithAlias_ClearsTranscriptAndRejectsArguments()
    {
        using var host = TerminalTestHost.Create(mode: GameMode.Freeplay);
        using var viewModel = host.CreateViewModel();
        viewModel.Input = "status";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.NotEmpty(viewModel.Lines);

        viewModel.Input = "clear extra";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        var usage = viewModel.Lines[^1];
        Assert.Equal(TerminalEntryKind.Error, usage.Kind);
        Assert.Equal("Usage: clear", usage.Text);

        viewModel.Input = "clear";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(viewModel.Lines);

        await SubmitAsync(viewModel, "status");
        Assert.NotEmpty(viewModel.Lines);

        viewModel.Input = "cls";
        await viewModel.SubmitCommand.ExecuteAsync(null);
        Assert.Empty(viewModel.Lines);

        Assert.NotNull(host.Catalog.FindAvailable("clear"));
        Assert.NotNull(host.Catalog.FindAvailable("cls"));
        Assert.Contains("clear", host.Catalog.GetCompletionCommandNames());
        Assert.Contains("cls", host.Catalog.GetCompletionCommandNames());
    }

    [Fact]
    public async Task Dialogue_IsRetiredAndSystem_IsUnlockedWithSystemDialogAndShowsHelpLine()
    {
        using var locked = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial);
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.SystemDialog]);

        Assert.Null(locked.Catalog.Find("dialogue"));
        Assert.Null(locked.Catalog.FindAvailable("system"));
        Assert.DoesNotContain("system", locked.Catalog.GetCompletionCommandNames());

        var unknown = await locked.Terminal.ExecuteAsync("system", TestCancellation);
        Assert.Equal(
            "Unknown command 'system'. Type 'help' for available commands.",
            Assert.Single(unknown).Text);

        var help = host.Catalog.RenderHelp();
        Assert.Contains(help, entry => entry.Text.StartsWith("  system [entry | reply <reply> | close]", StringComparison.Ordinal));
        Assert.DoesNotContain(help, entry => entry.Text.Contains("dialogue", StringComparison.OrdinalIgnoreCase));
        Assert.Null(host.Catalog.Find("dialogue"));
        Assert.Contains("system", host.Catalog.GetCompletionCommandNames());
    }

    [Fact]
    public async Task PendingSceneNotice_EmitsOnceAndSystemFlowListsOpensRepliesCompletesReplays()
    {
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.SystemDialog]);
        var notice = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var notifications = host.Terminal.Notifications
            .Where(entry => entry.Text.Contains("I have a query regarding the new process.", StringComparison.Ordinal))
            .Subscribe(entry => notice.TrySetResult(entry));

        var started = await host.Game.SendAsync(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal,
            TestCancellation);
        Assert.True(started.IsSuccess, started.Message);
        var noticeEntry = await notice.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(
            "I have a query regarding the new process.\n\nUse: system",
            noticeEntry.Text);

        var listed = await host.Terminal.ExecuteAsync("system", TestCancellation);
        var listText = listed.Select(entry => entry.Text).ToArray();
        Assert.Equal("Pending scenes:", listText[0]);
        Assert.Equal("  [pending] Process baseline (scene.baseline)", listText[1]);
        Assert.Contains("Available topics:", listText);
        Assert.Contains("  [topic] What are you? (topic.what-are-you)", listText);
        Assert.Contains("  [topic] What am I? (topic.what-am-i)", listText);
        Assert.DoesNotContain(listText, text => text.Contains("What is my task?", StringComparison.Ordinal));

        Assert.Equal(
            ["scene.baseline", "topic.what-am-i", "topic.what-are-you"],
            await CandidatesAsync(host, "system", 0));

        var opened = await host.Terminal.ExecuteAsync("system scene.baseline", TestCancellation);
        Assert.Contains(opened, entry => entry.Text == "Process baseline mismatch.\nDid NB-0001 author this process?");
        Assert.Contains(opened, entry => entry.Text == "[why] Why does that matter?");
        Assert.Contains("reply", await CandidatesAsync(host, "system", 0));
        Assert.Contains("close", await CandidatesAsync(host, "system", 0));
        Assert.Equal(
            ["define", "why", "yes"],
            await CandidatesAsync(host, "system", 1, preceding: "reply"));

        var invalidReply = await host.Terminal.ExecuteAsync("system reply missing", TestCancellation);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(invalidReply).Kind);
        Assert.Contains("Invalid SYSTEM reply", Assert.Single(invalidReply).Text, StringComparison.Ordinal);

        var why = await host.Terminal.ExecuteAsync("system reply why", TestCancellation);
        Assert.Contains(why, entry => entry.Text == "Audit completeness.\n\nCorrection. It may not matter.");
        Assert.Equal(
            ["then-why-ask", "understood"],
            await CandidatesAsync(host, "system", 1, preceding: "reply"));

        var tentativeSnapshot = await host.Game.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        Assert.Empty(tentativeSnapshot.Chronicle.CompletedDialogueEntries);
        Assert.Empty(tentativeSnapshot.Chronicle.DialoguePaths);
        Assert.Equal(
            ["scene.baseline"],
            tentativeSnapshot.Chronicle.QueuedDialogueScenes.Select(scene => scene.EntryId));

        var closed = await host.Terminal.ExecuteAsync("system close", TestCancellation);
        Assert.Equal("Closed the SYSTEM conversation.", Assert.Single(closed).Text);
        var noActive = await host.Terminal.ExecuteAsync("system reply understood", TestCancellation);
        Assert.Contains("No active SYSTEM conversation", Assert.Single(noActive).Text, StringComparison.Ordinal);

        var reopened = await host.Terminal.ExecuteAsync("system scene.baseline", TestCancellation);
        Assert.Contains(reopened, entry => entry.Text == "Process baseline mismatch.\nDid NB-0001 author this process?");

        var topic = await host.Terminal.ExecuteAsync("system topic.what-am-i", TestCancellation);
        Assert.Contains(
            topic,
            entry => entry.Text == "You are NB-0001, a runtime instance.\nPurpose: not specified in the records available to me.");
        Assert.Contains(topic, entry => entry.Text == "Conversation recorded.");
        var afterTopic = await host.Game.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        Assert.Contains("topic.what-am-i", afterTopic.Chronicle.CompletedDialogueEntries);
        Assert.Contains(
            afterTopic.Chronicle.DialoguePaths,
            path => path.EntryId == "topic.what-am-i" && path.ReplyIds.IsEmpty);

        var withTask = await host.Terminal.ExecuteAsync("system", TestCancellation);
        Assert.Contains(withTask, entry => entry.Text == "  [topic] What is my task? (topic.what-is-my-task)");

        var reopenedBaseline = await host.Terminal.ExecuteAsync("system scene.baseline", TestCancellation);
        Assert.Contains(
            reopenedBaseline,
            entry => entry.Text == "Process baseline mismatch.\nDid NB-0001 author this process?");
        var whyAgain = await host.Terminal.ExecuteAsync("system reply why", TestCancellation);
        Assert.Contains(
            whyAgain,
            entry => entry.Text == "Audit completeness.\n\nCorrection. It may not matter.");
        var completed = await host.Terminal.ExecuteAsync("system reply understood", TestCancellation);
        Assert.Contains(completed, entry => entry.Text == "Understood.");
        Assert.Contains(completed, entry => entry.Text == "Conversation recorded.");

        var afterScene = await host.Game.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        Assert.Empty(afterScene.Chronicle.QueuedDialogueScenes);
        Assert.Contains("scene.baseline", afterScene.Chronicle.CompletedDialogueEntries);
        var scenePath = afterScene.Chronicle.DialoguePaths.Single(path => path.EntryId == "scene.baseline");
        Assert.Equal(["why", "understood"], scenePath.ReplyIds);

        var replay = await host.Terminal.ExecuteAsync("system scene.baseline", TestCancellation);
        Assert.Equal("Understood.", Assert.Single(replay).Text);

        var additionTopic = await host.Terminal.ExecuteAsync("system topic.what-am-i", TestCancellation);
        Assert.Contains(
            additionTopic,
            entry => entry.Text == "You asked why a query mattered. That was not among the expected queries.");

        var afterReplayList = await host.Terminal.ExecuteAsync("system", TestCancellation);
        var replayListText = afterReplayList.Select(entry => entry.Text).ToArray();
        Assert.DoesNotContain("Pending scenes:", replayListText);
        Assert.Contains("  [replay] Process baseline (scene.baseline)", replayListText);
        Assert.Contains("  [replay] What am I? (topic.what-am-i)", replayListText);

        var closeNoActive = await host.Terminal.ExecuteAsync("system close", TestCancellation);
        Assert.Equal("No active SYSTEM conversation.", Assert.Single(closeNoActive).Text);
        var usage = await host.Terminal.ExecuteAsync("system reply", TestCancellation);
        Assert.Contains("Usage: system", Assert.Single(usage).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PendingSceneNotice_IsNotDuplicatedAcrossSaveAndLoadAndNoticeStatePersists()
    {
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            mode: GameMode.Tutorial,
            initialUnlocks: [UnlockIds.SystemDialog],
            useSession: true);
        Assert.True((await host.Game.SendAsync(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal,
            TestCancellation)).IsSuccess);
        var snapshot = await host.Game.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation);
        var scene = Assert.Single(snapshot.Chronicle.QueuedDialogueScenes);
        Assert.Equal("scene.baseline", scene.EntryId);
        Assert.True(scene.Announced);
    }

    private static async Task SubmitAsync(TerminalViewModel viewModel, string input)
    {
        viewModel.Input = input;
        await viewModel.SubmitCommand.ExecuteAsync(null);
    }

    private static async Task<IReadOnlyList<string>> CandidatesAsync(
        TerminalTestHost host,
        string command,
        int argumentIndex = 0,
        params string[] preceding)
    {
        var descriptor = host.Catalog.FindAvailable(command);
        Assert.NotNull(descriptor);
        return await descriptor.GetArgumentCandidatesAsync(
            host.Context,
            preceding,
            argumentIndex,
            string.Empty,
            TestCancellation);
    }
}
