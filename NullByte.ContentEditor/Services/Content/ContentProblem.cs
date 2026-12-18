namespace NullByte.ContentEditor.Services.Content;

public enum ContentProblemSeverity
{
    Error,
    Warning,
    Info
}

public sealed record ContentProblem(
    ContentProblemSeverity Severity,
    string Code,
    string FileKey,
    string FilePath,
    string? ItemId,
    string Path,
    string Message);
