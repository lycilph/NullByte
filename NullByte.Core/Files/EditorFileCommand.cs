namespace NullByte.Core.Files;

/// <summary>
/// Reads or writes a virtual file. Without <paramref name="TargetServerId"/> the file is on the
/// player's currently connected server and <paramref name="Path"/> resolves against the working
/// directory. With a target server, the file must live on that discovered server and
/// <paramref name="Path"/> is root-relative (a leading '/' is optional).
/// </summary>
public sealed record EditorFileCommand(
    EditorFileOperation Operation,
    string Path,
    string? Content = null,
    string? ExpectedServerId = null,
    DateTimeOffset? ExpectedModifiedAt = null,
    Guid? TargetServerId = null,
    bool MustNotExist = false) : ICommand<EditorFileResult>;

public enum EditorFileOperation
{
    Read,
    Write
}

/// <summary>Result of an editor file operation, including the resolved virtual path and server.</summary>
public sealed record EditorFileResult(
    string ServerId,
    string Hostname,
    string Path,
    string Content,
    DateTimeOffset ModifiedAt);
