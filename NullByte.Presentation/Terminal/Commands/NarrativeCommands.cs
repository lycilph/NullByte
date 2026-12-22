using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class NarrativeCommands
{
    private readonly IGame game;

    public NarrativeCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors(TerminalCompletionComponents components) =>
    [
        new(
            "journal",
            "  journal [guide]      Show narrative entries and mark them seen",
            static () => true,
            JournalAsync),
        new(
            "guide",
            "  guide                Show journal guide entries from unlocked features",
            static () => true,
            GuideAsync),
        new(
            "dialogue",
            "  dialogue [entry [reply|complete]]  Review queued dialogue scenes or choose a reply",
            IsDialogueAvailable,
            DialogueAsync,
            [
                new TerminalArgumentCompletion(components.QueuedDialogueEntries),
                new TerminalArgumentCompletion(components.DialogueActions)
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> JournalAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 2 && string.Equals(arguments[1], "guide", StringComparison.OrdinalIgnoreCase))
            return await GuideAsync(arguments, cancellationToken).ConfigureAwait(false);
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: journal [guide]")];

        var entries = game.Current.Narrative.Entries;
        if (entries.IsDefaultOrEmpty)
            return [new("No narrative entries.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry>(entries.Length);
        var unseen = new List<long>();
        foreach (var entry in entries)
        {
            if (entry.Seen)
            {
                lines.Add(new(entry.Text, TerminalEntryKind.Output));
                continue;
            }

            lines.Add(new($"[new] {entry.Text}", TerminalEntryKind.Output));
            unseen.Add(entry.EntryId);
        }

        foreach (var entryId in unseen)
        {
            var result = await game.SendAsync(new MarkNarrativeSeenCommand(entryId), Actor.Terminal, cancellationToken);
            if (!result.IsSuccess)
                return [TerminalFormat.Error(result.Message ?? "Unable to mark narrative entry seen.")];
        }

        return lines;
    }

    public async Task<IReadOnlyList<TerminalEntry>> GuideAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count > 2 ||
            (arguments.Count == 2 && !string.Equals(arguments[1], "guide", StringComparison.OrdinalIgnoreCase)))
        {
            return [TerminalFormat.Error("Usage: journal guide")];
        }

        var guide = await game.QueryAsync(new GetJournalGuideQuery(), cancellationToken).ConfigureAwait(false);
        if (guide.Entries.IsDefaultOrEmpty)
            return [new("No guide entries available.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry> { new("Journal guide:", TerminalEntryKind.System) };
        foreach (var entry in guide.Entries)
        {
            lines.Add(new($"{entry.Title} [{entry.Id}]", TerminalEntryKind.Output));
            lines.Add(new($"  {entry.Content}", TerminalEntryKind.Output));
        }
        return lines;
    }

    public async Task<IReadOnlyList<TerminalEntry>> DialogueAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count > 3)
            return [TerminalFormat.Error("Usage: dialogue [entry [reply|complete]]")];

        if (arguments.Count == 1)
            return ListDialogueScenes();

        var entryId = arguments[1];
        var scene = FindScene(entryId);
        if (scene is null)
            return [TerminalFormat.Error($"No queued dialogue scene: '{entryId}'.")];

        if (arguments.Count == 2)
            return DescribeScene(scene);

        if (string.Equals(arguments[2], "complete", StringComparison.OrdinalIgnoreCase))
        {
            var completed = await game.SendAsync(
                new CompleteDialogueEntryCommand(scene.EntryId),
                Actor.Terminal,
                cancellationToken).ConfigureAwait(false);
            return completed.IsSuccess
                ? [new($"Completed dialogue entry {scene.EntryId}.", TerminalEntryKind.Output)]
                : [TerminalFormat.Error(completed.Message ?? "Unable to complete dialogue entry.")];
        }

        var chosen = await game.SendAsync(
            new ChooseDialogueReplyCommand(scene.EntryId, arguments[2]),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        return chosen.IsSuccess
            ? [new($"Chose reply {arguments[2]} in {scene.EntryId}.", TerminalEntryKind.Output)]
            : [TerminalFormat.Error(chosen.Message ?? "Unable to choose dialogue reply.")];
    }

    private bool IsDialogueAvailable() =>
        game.Current.Progression.Unlocked.Any(id =>
            string.Equals(id, UnlockIds.DialogueCommand, StringComparison.Ordinal));

    private IReadOnlyList<TerminalEntry> ListDialogueScenes()
    {
        var scenes = game.Current.Narrative.QueuedDialogueScenes;
        if (scenes.IsDefaultOrEmpty)
            return [new("No queued dialogue scenes.", TerminalEntryKind.System)];

        var lines = new List<TerminalEntry> { new("Queued dialogue scenes:", TerminalEntryKind.System) };
        foreach (var scene in scenes)
        {
            lines.Add(new($"{scene.Title} ({scene.EntryId})", TerminalEntryKind.Output));
            lines.Add(new($"  {scene.Text}", TerminalEntryKind.Output));
            foreach (var reply in scene.Replies)
                lines.Add(new($"  [{reply.Id}] {reply.Text}", TerminalEntryKind.Output));
            if (scene.CanComplete)
                lines.Add(new($"  Complete with: dialogue {scene.EntryId} complete", TerminalEntryKind.Output));
        }
        return lines;
    }

    private IReadOnlyList<TerminalEntry> DescribeScene(DialogueSceneView scene)
    {
        var lines = new List<TerminalEntry>
        {
            new($"{scene.Title} ({scene.EntryId})", TerminalEntryKind.Output),
            new(scene.Text, TerminalEntryKind.Output)
        };
        foreach (var reply in scene.Replies)
            lines.Add(new($"[{reply.Id}] {reply.Text}", TerminalEntryKind.Output));
        if (scene.CanComplete)
            lines.Add(new($"Complete with: dialogue {scene.EntryId} complete", TerminalEntryKind.System));
        return lines;
    }

    private DialogueSceneView? FindScene(string entryId) =>
        game.Current.Narrative.QueuedDialogueScenes.FirstOrDefault(scene =>
            string.Equals(scene.EntryId, entryId, StringComparison.OrdinalIgnoreCase));
}
