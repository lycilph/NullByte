using NullByte.Core.GameRuntime.Commands;

namespace NullByte.Core.Files;

/// <summary>Reads or writes a file on the player's currently connected server.</summary>
public sealed record EditorFileCommand(
    EditorFileOperation Operation,
    string Path,
    string? Content = null,
    string? ExpectedServerId = null,
    DateTimeOffset? ExpectedModifiedAt = null) : ICommand<EditorFileResult>;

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
