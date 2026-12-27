namespace NullByte.Core.Gameplay.Chronicle;

internal sealed class DialogueSceneState(string entryId, string nodeId, bool announced = false)
{
    public string EntryId { get; } = entryId;

    public string NodeId { get; set; } = nodeId;

    public bool Announced { get; set; } = announced;
}
