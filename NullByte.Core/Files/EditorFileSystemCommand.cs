namespace NullByte.Core.Files;

/// <summary>Mutates a discovered server's virtual filesystem on the game-state owner thread.</summary>
public sealed record EditorFileSystemCommand(
    EditorFileSystemOperation Operation,
    Guid TargetServerId,
    string Path,
    string? DestinationPath = null,
    bool Recursive = false) : ICommand<EditorFileSystemResult>;

public enum EditorFileSystemOperation
{
    CreateDirectory,
    Delete,
    Move
}

/// <summary>Result of a virtual filesystem mutation.</summary>
public sealed record EditorFileSystemResult(
    string ServerId,
    string Hostname,
    string Path,
    string? DestinationPath,
    bool IsDirectory);
