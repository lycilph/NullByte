namespace NullByte.Content.Progression;

/// <summary>
/// Describes a validation issue in authored progression content.
/// </summary>
public sealed record ProgressionContentValidationError(string Code, string Path, string Message);
