using NullByte.Core.Domain;

namespace NullByte.Core.Narrative.Dialogue;

/// <summary>
/// Runs the channel to SYSTEM: a menu of topics and scenes, and the conversation the player picks from it.
/// It is host-neutral: it hands back lines and numbered choices and the host decides how they look.
/// All methods are expected to run on the game thread.
/// </summary>
/// <remarks>
/// A conversation only counts once it has finished. Closing the channel part way through drops it without
/// recording anything, so the scene is still pending and starts again from the top.
/// </remarks>
public sealed class DialogueService
{
    private readonly NarrativeState state;
    private readonly DialogueCatalog catalog;

    private bool isOpen;
    private Conversation? conversation;
    private IReadOnlyList<DialogueEntry> menu = [];

    public DialogueService(NarrativeState state, DialogueCatalog? catalog = null)
    {
        ArgumentNullException.ThrowIfNull(state);

        this.state = state;
        this.catalog = catalog ?? DialogueCatalog.Default;
    }

    /// <summary>Whether the channel is open.</summary>
    public bool IsOpen => isOpen;

    /// <summary>The ID of the message that tells the player a scene is waiting.</summary>
    public static string PendingMessageId(string entryId) => "dialogue.pending." + entryId;

    /// <summary>The scenes that are available but not yet finished, in catalog order.</summary>
    public IReadOnlyList<DialogueEntry> GetPendingScenes()
        => catalog.Entries.Where(entry => entry.Kind == DialogueEntryKind.Scene && IsPending(entry)).ToArray();

    /// <summary>
    /// Opens the channel and returns the menu, or the conversation that is already under way.
    /// </summary>
    public DialogueView Open()
    {
        isOpen = true;

        return conversation is { } current
            ? ConversationView([new DialogueLine(DialogueSpeaker.System, Render(current.Node))], current.Node)
            : BuildMenu([]);
    }

    /// <summary>Closes the channel. A conversation that is not finished is dropped and nothing is recorded.</summary>
    public void Close()
    {
        isOpen = false;
        conversation = null;
        menu = [];
    }

    /// <summary>
    /// Picks an option of the menu or a reply of the conversation, by the number it was shown with.
    /// </summary>
    /// <returns>What to show next, or null if the channel is closed or the number is not one of the options.</returns>
    public DialogueView? Choose(int number)
    {
        if (!isOpen)
            return null;

        return conversation is null ? ChooseEntry(number) : ChooseReply(number);
    }

    private DialogueView? ChooseEntry(int number)
    {
        if (number < 1 || number > menu.Count)
            return null;

        var entry = menu[number - 1];

        if (entry.Kind == DialogueEntryKind.Scene && state.CompletedDialogues.Contains(entry.Id))
            return BuildMenu(Transcript(entry));

        var root = catalog.GetNode(entry.RootNodeId);
        var lines = new List<DialogueLine> { new(DialogueSpeaker.System, Render(root)) };

        if (root.ReplyList.Count > 0)
        {
            conversation = new Conversation(entry, root);
            return ConversationView(lines, root);
        }

        state.CompleteDialogue(entry.Id);
        return BuildMenu(lines);
    }

    private DialogueView? ChooseReply(int number)
    {
        var current = conversation!;
        var replies = current.Node.ReplyList;

        if (number < 1 || number > replies.Count)
            return null;

        var reply = replies[number - 1];
        current.Choices.Add((current.Node.Id, reply.Id));

        var lines = new List<DialogueLine> { new(DialogueSpeaker.Player, reply.Text) };

        if (reply.NextNodeId is not null)
        {
            var next = catalog.GetNode(reply.NextNodeId);
            lines.Add(new DialogueLine(DialogueSpeaker.System, Render(next)));

            if (next.ReplyList.Count > 0)
            {
                current.Node = next;
                return ConversationView(lines, next);
            }
        }

        // The conversation has ended: only now do the choices count.
        foreach (var (nodeId, replyId) in current.Choices)
            state.RecordDialogueChoice(nodeId, replyId);

        state.CompleteDialogue(current.Entry.Id);
        conversation = null;

        return BuildMenu(lines);
    }

    private bool IsAvailable(DialogueEntry entry) => entry.RequirementList.All(condition => condition.IsMet(state));

    private bool IsPending(DialogueEntry entry) => IsAvailable(entry) && !state.CompletedDialogues.Contains(entry.Id);

    private DialogueView BuildMenu(IReadOnlyList<DialogueLine> lines)
    {
        var available = catalog.Entries.Where(IsAvailable).ToArray();

        // Queries SYSTEM is waiting on first, then what the player can ask, then scenes that can be read again.
        menu =
        [
            .. available.Where(entry => entry.Kind == DialogueEntryKind.Scene && IsPending(entry)),
            .. available.Where(entry => entry.Kind == DialogueEntryKind.Topic),
            .. available.Where(entry => entry.Kind == DialogueEntryKind.Scene && !IsPending(entry))
        ];

        var choices = menu
            .Select((entry, index) => new DialogueChoice(index + 1, entry.Title, Tag(entry)))
            .ToArray();

        return new DialogueView(DialogueViewKind.Menu, lines, choices);
    }

    private string? Tag(DialogueEntry entry)
    {
        var completed = state.CompletedDialogues.Contains(entry.Id);

        return entry.Kind switch
        {
            DialogueEntryKind.Scene => completed ? "replay" : "query pending",
            _ => completed ? null : "new"
        };
    }

    private static DialogueView ConversationView(IReadOnlyList<DialogueLine> lines, DialogueNode node)
        => new(
            DialogueViewKind.Conversation,
            lines,
            node.ReplyList.Select((reply, index) => new DialogueChoice(index + 1, reply.Text)).ToArray());

    // A node's text, plus the extra lines whose conditions hold now.
    private string Render(DialogueNode node)
    {
        var additions = node.AdditionList.Where(addition => addition.When.IsMet(state)).Select(addition => addition.Text);

        return string.Join("\n", additions.Prepend(node.Text));
    }

    // What was said in a finished scene, rebuilt from the content and the choices the player made.
    private IReadOnlyList<DialogueLine> Transcript(DialogueEntry entry)
    {
        var lines = new List<DialogueLine>();
        var node = catalog.GetNode(entry.RootNodeId);

        while (true)
        {
            lines.Add(new DialogueLine(DialogueSpeaker.System, Render(node)));

            if (!state.DialogueChoices.TryGetValue(node.Id, out var replyId)
                || node.ReplyList.FirstOrDefault(reply => reply.Id == replyId) is not { } reply)
            {
                break;
            }

            lines.Add(new DialogueLine(DialogueSpeaker.Player, reply.Text));

            if (reply.NextNodeId is null)
                break;

            node = catalog.GetNode(reply.NextNodeId);
        }

        return lines;
    }

    private sealed class Conversation(DialogueEntry entry, DialogueNode node)
    {
        public DialogueEntry Entry { get; } = entry;

        public DialogueNode Node { get; set; } = node;

        public List<(string NodeId, string ReplyId)> Choices { get; } = [];
    }
}
