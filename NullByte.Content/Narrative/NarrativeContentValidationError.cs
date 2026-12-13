namespace NullByte.Content.Narrative;

/// <summary>Describes a validation issue in authored narrative content.</summary>
public sealed record NarrativeContentValidationError(string Code, string Path, string Message);
