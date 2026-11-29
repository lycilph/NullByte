namespace NullByte.Core.Narrative.Dialogue;

public enum DialogueSpeaker
{
    System,
    Player
}

/// <summary>One line of a conversation, host-neutral: the host decides how each speaker looks.</summary>
public sealed record DialogueLine(DialogueSpeaker Speaker, string Text);

/// <summary>An option the player can pick by number.</summary>
/// <param name="Number">The number the player types to pick it, starting at one.</param>
/// <param name="Text">What the option says.</param>
/// <param name="Tag">A short marker such as "query pending" or "new", or null.</param>
public sealed record DialogueChoice(int Number, string Text, string? Tag = null);

public enum DialogueViewKind
{
    /// <summary>The list of topics and scenes.</summary>
    Menu,

    /// <summary>A conversation under way: SYSTEM has said something and the player must reply.</summary>
    Conversation
}

/// <summary>What the host shows after opening the channel or choosing an option.</summary>
public sealed record DialogueView(DialogueViewKind Kind, IReadOnlyList<DialogueLine> Lines, IReadOnlyList<DialogueChoice> Choices);
