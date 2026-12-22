using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using System.Reactive.Linq;

namespace NullByte.Presentation.Tests.Terminal;

public sealed class NarrativeCompletionCommandsTests
{
    private static readonly GameLoopOptions StepOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task DialogueCommand_IsUnlockedByReadingBootstrapLogThenGuidesAndCompletesScene()
    {
        using var host = TerminalTestHost.Create(
            loopOptions: StepOptions,
            setup: TestSetup.Starter with
            {
                RandomSeed = 0,
                InitialUnlocks = [UnlockIds.RemoteConnect]
            },
            useRules: true);

        var locked = await host.Terminal.ExecuteAsync("dialogue", TestCancellation);
        Assert.Equal(
            "Unknown command 'dialogue'. Type 'help' for available commands.",
            Assert.Single(locked).Text);
        Assert.Null(host.Catalog.FindAvailable("dialogue"));
        Assert.DoesNotContain("dialogue", host.Catalog.GetCompletionCommandNames());
        var lockedDescriptor = host.Catalog.Find("dialogue");
        Assert.NotNull(lockedDescriptor);
        Assert.Empty(await lockedDescriptor.GetArgumentCandidatesAsync(
            host.Context,
            [],
            0,
            string.Empty,
            TestCancellation));

        var queued = new TaskCompletionSource<DialogueSceneQueued>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = host.Game.Events
            .OfType<DialogueSceneQueued>()
            .Subscribe(gameEvent => queued.TrySetResult(gameEvent));

        var scan = await host.Terminal.ExecuteAsync("scan", TestCancellation);
        Assert.Contains(scan, entry => entry.Text.Contains("Newly discovered", StringComparison.Ordinal));
        var read = await host.Terminal.ExecuteAsync("cat notes/boot.txt", TestCancellation);
        Assert.Contains(read, entry => entry.Text.Contains("NB-0001 initialized", StringComparison.Ordinal));
        var queuedEvent = await queued.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.Equal(GameContent.BootstrapDialogueId, queuedEvent.EntryId);
        Assert.NotNull(host.Catalog.FindAvailable("dialogue"));
        Assert.Contains("dialogue", host.Catalog.GetCompletionCommandNames());
        Assert.Contains(UnlockIds.DialogueCommand, host.Game.Current.Progression.Unlocked);
        Assert.Equal([GameContent.BootstrapDiscoveryId], host.Game.Current.Narrative.Discoveries);
        Assert.Equal(
            [GameContent.BootstrapDialogueId],
            await CandidatesAsync(host, "dialogue"));
        Assert.Equal(
            ["ignore", "query"],
            await CandidatesAsync(
                host,
                "dialogue",
                argumentIndex: 1,
                preceding: [GameContent.BootstrapDialogueId]));
        Assert.Empty(await CandidatesAsync(
            host,
            "dialogue",
            argumentIndex: 1,
            preceding: ["missing"]));

        var guide = await host.Terminal.ExecuteAsync("guide", TestCancellation);
        Assert.Contains(guide, entry => entry.Text.Contains("NETWORK CONNECTION", StringComparison.Ordinal));
        Assert.Contains(guide, entry => entry.Text.Contains("DIALOGUE", StringComparison.Ordinal));
        Assert.DoesNotContain(guide, entry => entry.Text.Contains("HARDWARE", StringComparison.Ordinal));
        var journalGuide = await host.Terminal.ExecuteAsync("journal guide", TestCancellation);
        Assert.Equal(guide.Select(entry => entry.Text), journalGuide.Select(entry => entry.Text));

        var listed = await host.Terminal.ExecuteAsync("dialogue", TestCancellation);
        Assert.Contains(listed, entry => entry.Text.Contains("Earlier initialization", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("[query] Search the fragment", StringComparison.Ordinal));
        Assert.Contains(listed, entry => entry.Text.Contains("[ignore] Set the fragment", StringComparison.Ordinal));

        var incomplete = await host.Terminal.ExecuteAsync(
            $"dialogue {GameContent.BootstrapDialogueId} complete",
            TestCancellation);
        Assert.Equal(TerminalEntryKind.Error, Assert.Single(incomplete).Kind);
        Assert.Contains("still has replies", Assert.Single(incomplete).Text, StringComparison.Ordinal);

        var chosen = await host.Terminal.ExecuteAsync(
            $"dialogue {GameContent.BootstrapDialogueId} query",
            TestCancellation);
        Assert.Equal(
            $"Chose reply query in {GameContent.BootstrapDialogueId}.",
            Assert.Single(chosen).Text);
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        var advanced = Assert.Single(host.Game.Current.Narrative.QueuedDialogueScenes);
        Assert.Equal("query-result", advanced.NodeId);
        Assert.True(advanced.CanComplete);
        Assert.Equal(
            ["complete"],
            await CandidatesAsync(
                host,
                "dialogue",
                argumentIndex: 1,
                preceding: [GameContent.BootstrapDialogueId]));

        var completed = await host.Terminal.ExecuteAsync(
            $"dialogue {GameContent.BootstrapDialogueId} complete",
            TestCancellation);
        Assert.Equal(
            $"Completed dialogue entry {GameContent.BootstrapDialogueId}.",
            Assert.Single(completed).Text);
        await host.Game.QueryAsync(new GetMoneyQuery(), TestCancellation);
        Assert.True(host.Game.Current.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Equal(
            [GameContent.BootstrapDialogueId],
            host.Game.Current.Narrative.CompletedDialogueEntries);
        Assert.Empty(await CandidatesAsync(host, "dialogue"));
        Assert.Empty(await CandidatesAsync(
            host,
            "dialogue",
            argumentIndex: 1,
            preceding: [GameContent.BootstrapDialogueId]));

        var usage = await host.Terminal.ExecuteAsync("dialogue a b c d", TestCancellation);
        Assert.Contains("Usage: dialogue", Assert.Single(usage).Text, StringComparison.Ordinal);
        var unknownScene = await host.Terminal.ExecuteAsync("dialogue missing", TestCancellation);
        Assert.Contains("No queued dialogue scene", Assert.Single(unknownScene).Text, StringComparison.Ordinal);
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
