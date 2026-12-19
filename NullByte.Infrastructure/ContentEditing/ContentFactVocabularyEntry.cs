namespace NullByte.Infrastructure.ContentEditing;

/// <summary>Read-only fact metadata exposed to authoring tools without exposing Core or Domain.</summary>
public sealed record ContentFactVocabularyEntry(
    string Id,
    IReadOnlyDictionary<string, string> PayloadFields);
