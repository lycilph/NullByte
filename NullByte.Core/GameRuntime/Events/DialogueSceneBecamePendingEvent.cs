namespace NullByte.Core.GameRuntime.Events;

/// <summary>Published once when a Scene first becomes pending for the current run.</summary>
public sealed record DialogueSceneBecamePendingEvent(
    long Sequence,
    string SceneId,
    string? Notice) : GameEvent(Sequence);
