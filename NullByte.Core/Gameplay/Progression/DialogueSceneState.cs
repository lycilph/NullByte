namespace NullByte.Core.Gameplay.Progression;

internal sealed class DialogueSceneState(string entryId, string nodeId)
{
    public string EntryId { get; } = entryId;

    public string NodeId { get; set; } = nodeId;
}

internal sealed record DialogueChoiceState(string EntryId, string NodeId, string ReplyId);
