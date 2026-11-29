namespace NullByte.Core.Narrative.Dialogue;

/// <summary>Whether an entry is something the player asks about, or a query SYSTEM puts to the player.</summary>
public enum DialogueEntryKind
{
    /// <summary>A question the player can ask once its requirements are met.</summary>
    Topic,

    /// <summary>A short exchange SYSTEM starts. It waits as a pending query until the player opens it.</summary>
    Scene
}

/// <summary>One thing the player can say at a node. A reply without a next node ends the conversation.</summary>
public sealed record DialogueReply(string Id, string Text, string? NextNodeId = null);

/// <summary>An extra line appended to a node's text while its condition holds. This is how earlier choices are referred back to.</summary>
public sealed record DialogueAddition(DialogueCondition When, string Text);

/// <summary>
/// One thing SYSTEM says. With replies the player answers and the conversation goes on; without any
/// the node is an ending.
/// </summary>
public sealed record DialogueNode(
    string Id,
    string Text,
    IReadOnlyList<DialogueReply>? Replies = null,
    IReadOnlyList<DialogueAddition>? Additions = null)
{
    public IReadOnlyList<DialogueReply> ReplyList => Replies ?? [];

    public IReadOnlyList<DialogueAddition> AdditionList => Additions ?? [];
}

/// <summary>
/// The start of a conversation: a topic in the query channel's menu, or a scene SYSTEM initiates.
/// Act is content organisation only, like <see cref="NarrativeEntry.Act"/>.
/// </summary>
/// <param name="Id">The stable ID of the entry.</param>
/// <param name="Kind">Whether the player asks it or SYSTEM does.</param>
/// <param name="Act">The story act it belongs to.</param>
/// <param name="Title">What the menu shows.</param>
/// <param name="RootNodeId">The node the conversation starts at.</param>
/// <param name="Requires">All of these must hold for the entry to be available.</param>
/// <param name="PendingNotice">The message that announces a scene. Required for scenes, not allowed for topics.</param>
public sealed record DialogueEntry(
    string Id,
    DialogueEntryKind Kind,
    NarrativeAct Act,
    string Title,
    string RootNodeId,
    IReadOnlyList<DialogueCondition>? Requires = null,
    string? PendingNotice = null)
{
    public IReadOnlyList<DialogueCondition> RequirementList => Requires ?? [];
}
