using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using System.Collections.Immutable;

namespace NullByte.Presentation.Terminal.Commands;

public sealed class NarrativeCommands
{
    private readonly IGame game;
    private readonly IGameSession? session;
    private IGame? activeOwner;
    private string? activeEntryId;
    private ImmutableArray<string> tentativePath = [];

    public NarrativeCommands(IGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        this.game = game;
        session = game as IGameSession;
    }

    public IReadOnlyList<TerminalCommandDescriptor> CreateDescriptors() =>
    [
        new(
            "journal",
            "  journal [guide]      Show narrative entries and mark them seen",
            IsHostControlAvailable,
            JournalAsync),
        new(
            "guide",
            "  guide                Show journal guide entries from unlocked features",
            IsHostControlAvailable,
            GuideAsync),
        new(
            "system",
            "  system [entry | reply <reply> | close]  Open the SYSTEM channel",
            IsSystemAvailable,
            SystemAsync,
            [
                new TerminalArgumentCompletion(new SystemEntryCompletionProvider(this)),
                new TerminalArgumentCompletion(
                    new SystemReplyCompletionProvider(this),
                    static preceding => preceding.Count > 0 &&
                        string.Equals(preceding[0], "reply", StringComparison.OrdinalIgnoreCase))
            ])
    ];

    public async Task<IReadOnlyList<TerminalEntry>> JournalAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        if (arguments.Count == 2 && string.Equals(arguments[1], "guide", StringComparison.OrdinalIgnoreCase))
            return await GuideAsync([arguments[0]], cancellationToken).ConfigureAwait(false);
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
        if (arguments.Count != 1)
            return [TerminalFormat.Error("Usage: guide")];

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

    public async Task<IReadOnlyList<TerminalEntry>> SystemAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        ValidateSession();
        if (arguments.Count > 3)
            return [Usage];

        if (arguments.Count == 1)
            return await ListSystemAsync(cancellationToken).ConfigureAwait(false);

        if (arguments.Count == 2 && string.Equals(arguments[1], "close", StringComparison.OrdinalIgnoreCase))
        {
            if (activeEntryId is null)
                return [new("No active SYSTEM conversation.", TerminalEntryKind.System)];
            ClearActive();
            return [new("Closed the SYSTEM conversation.", TerminalEntryKind.System)];
        }

        if (arguments.Count == 3 && string.Equals(arguments[1], "reply", StringComparison.OrdinalIgnoreCase))
            return await ReplyAsync(arguments[2], cancellationToken).ConfigureAwait(false);

        if (arguments.Count != 2 || string.Equals(arguments[1], "reply", StringComparison.OrdinalIgnoreCase))
            return [Usage];

        return await OpenAsync(arguments[1], cancellationToken).ConfigureAwait(false);
    }

    internal async Task<IReadOnlyList<string>> GetSystemArgumentCandidatesAsync(CancellationToken cancellationToken)
    {
        ValidateSession();
        var entries = await game.QueryAsync(new GetDialogueEntriesQuery(), cancellationToken).ConfigureAwait(false);
        var candidates = new List<string>();
        foreach (var entry in entries.Entries)
            candidates.Add(entry.Id);
        if (activeEntryId is not null)
        {
            candidates.Add("reply");
            candidates.Add("close");
        }
        return candidates;
    }

    internal async Task<IReadOnlyList<string>> GetReplyCandidatesAsync(CancellationToken cancellationToken)
    {
        ValidateSession();
        if (activeEntryId is null)
            return [];

        var conversation = await game.QueryAsync(
            new GetDialogueConversationQuery(activeEntryId, tentativePath),
            cancellationToken).ConfigureAwait(false);
        if (conversation is null || conversation.IsComplete)
            return [];
        return conversation.Replies.Select(reply => reply.Id).ToArray();
    }

    private async Task<IReadOnlyList<TerminalEntry>> ListSystemAsync(CancellationToken cancellationToken)
    {
        var result = await game.QueryAsync(new GetDialogueEntriesQuery(), cancellationToken).ConfigureAwait(false);
        if (result.Entries.IsDefaultOrEmpty)
            return [new("No SYSTEM entries are available.", TerminalEntryKind.System)];

        var pending = result.Entries
            .Where(entry => entry.Kind == DialogueEntryKind.Scene && entry.IsPending && !entry.IsCompleted)
            .ToArray();
        var topics = result.Entries
            .Where(entry => entry.Kind == DialogueEntryKind.Topic && !entry.IsCompleted)
            .ToArray();
        var completed = result.Entries
            .Where(entry => entry.IsCompleted)
            .ToArray();

        var lines = new List<TerminalEntry>();
        AppendGroup(lines, "Pending scenes:", pending, static title => $"[pending] {title}");
        AppendGroup(lines, "Available topics:", topics, static title => $"[topic] {title}");
        AppendGroup(lines, "Completed:", completed, static title => $"[replay] {title}");
        if (lines.Count == 0)
            return [new("No SYSTEM entries are available.", TerminalEntryKind.System)];
        return lines;
    }

    private static void AppendGroup(
        List<TerminalEntry> lines,
        string heading,
        IReadOnlyList<DialogueEntrySummaryQueryResult> entries,
        Func<string, string> label)
    {
        if (entries.Count == 0)
            return;
        if (lines.Count > 0)
            lines.Add(new TerminalEntry(string.Empty, TerminalEntryKind.Output));
        lines.Add(new(heading, TerminalEntryKind.System));
        foreach (var entry in entries)
            lines.Add(new($"  {label(entry.Title)} ({entry.Id})", TerminalEntryKind.Output));
    }

    private async Task<IReadOnlyList<TerminalEntry>> OpenAsync(string entryId, CancellationToken cancellationToken)
    {
        var result = await game.QueryAsync(new GetDialogueEntriesQuery(), cancellationToken).ConfigureAwait(false);
        var summary = result.Entries.FirstOrDefault(entry =>
            string.Equals(entry.Id, entryId, StringComparison.OrdinalIgnoreCase));
        if (summary is null)
            return [TerminalFormat.Error($"No available SYSTEM entry: '{entryId}'.")];

        var conversation = await game.QueryAsync(
            new GetDialogueConversationQuery(summary.Id),
            cancellationToken).ConfigureAwait(false);
        if (conversation is null)
            return [TerminalFormat.Error($"No available SYSTEM entry: '{entryId}'.")];

        if (summary.Kind == DialogueEntryKind.Scene && summary.IsCompleted)
        {
            ClearActive();
            return FormatConversation(conversation);
        }

        activeOwner = CurrentOwner();
        activeEntryId = summary.Id;
        tentativePath = [];

        if (conversation.IsComplete)
            return await CompleteActiveAsync(tentativePath, conversation, cancellationToken).ConfigureAwait(false);

        return FormatConversation(conversation);
    }

    private async Task<IReadOnlyList<TerminalEntry>> ReplyAsync(string replyId, CancellationToken cancellationToken)
    {
        if (activeEntryId is null)
            return [TerminalFormat.Error("No active SYSTEM conversation.")];

        var nextPath = tentativePath.Add(replyId);
        var conversation = await game.QueryAsync(
            new GetDialogueConversationQuery(activeEntryId, nextPath),
            cancellationToken).ConfigureAwait(false);
        if (conversation is null)
            return [TerminalFormat.Error($"Invalid SYSTEM reply: '{replyId}'.")];

        if (!conversation.IsComplete)
        {
            tentativePath = nextPath;
            return FormatConversation(conversation);
        }

        return await CompleteActiveAsync(nextPath, conversation, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<TerminalEntry>> CompleteActiveAsync(
        ImmutableArray<string> path,
        DialogueConversationQueryResult conversation,
        CancellationToken cancellationToken)
    {
        var entryId = activeEntryId;
        if (entryId is null)
            return FormatConversation(conversation);

        var completion = await game.SendAsync(
            new CompleteDialogueEntryCommand(entryId, path),
            Actor.Terminal,
            cancellationToken).ConfigureAwait(false);
        if (!completion.IsSuccess)
            return [TerminalFormat.Error(completion.Message ?? "Unable to complete the SYSTEM conversation.")];

        ClearActive();
        var lines = new List<TerminalEntry>();
        lines.AddRange(FormatConversation(conversation));
        lines.Add(new("Conversation recorded.", TerminalEntryKind.System));
        return lines;
    }

    private static IReadOnlyList<TerminalEntry> FormatConversation(DialogueConversationQueryResult conversation)
    {
        var lines = new List<TerminalEntry>
        {
            new(conversation.Text, TerminalEntryKind.Output)
        };
        foreach (var addition in conversation.Additions)
            lines.Add(new(addition, TerminalEntryKind.Output));
        foreach (var reply in conversation.Replies)
            lines.Add(new($"[{reply.Id}] {reply.Text}", TerminalEntryKind.Output));
        return lines;
    }

    private void ValidateSession()
    {
        if (activeEntryId is null)
            return;
        if (ReferenceEquals(activeOwner, CurrentOwner()))
            return;
        ClearActive();
    }

    private IGame CurrentOwner() => session?.Active ?? game;

    private void ClearActive()
    {
        activeOwner = null;
        activeEntryId = null;
        tentativePath = [];
    }

    private bool IsHostControlAvailable() => TerminalCapabilities.IsUnlocked(game, UnlockIds.HostControls);

    private bool IsSystemAvailable() => TerminalCapabilities.IsUnlocked(game, UnlockIds.SystemDialog);

    private static TerminalEntry Usage =>
        TerminalFormat.Error("Usage: system [entry | reply <reply> | close]");

    private sealed class SystemEntryCompletionProvider(NarrativeCommands owner) : ITerminalCompletionProvider
    {
        public async Task<IReadOnlyList<string>> GetCandidatesAsync(
            TerminalCompletionContext context,
            TerminalCompletionRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(request);
            if (request.PrecedingArguments.Count != 0)
                return [];
            try
            {
                return await owner.GetSystemArgumentCandidatesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return [];
            }
        }
    }

    private sealed class SystemReplyCompletionProvider(NarrativeCommands owner) : ITerminalCompletionProvider
    {
        public async Task<IReadOnlyList<string>> GetCandidatesAsync(
            TerminalCompletionContext context,
            TerminalCompletionRequest request,
            CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(request);
            if (request.PrecedingArguments.Count == 0)
                return [];
            try
            {
                return await owner.GetReplyCandidatesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                return [];
            }
        }
    }
}
