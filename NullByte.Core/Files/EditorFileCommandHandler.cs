using NullByte.Domain;
using NullByte.Domain.Files;

namespace NullByte.Core.Files;

/// <summary>Executes editor file operations on the game-state owner thread.</summary>
public sealed class EditorFileCommandHandler : ICommandHandler<EditorFileCommand, EditorFileResult>
{
    public CommandResult<EditorFileResult> Handle(
        EditorFileCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(command.Path))
            return CommandResult<EditorFileResult>.Rejected("invalid-file-path", "A file path is required.");

        if (state.Player.CurrentServerId is not { } serverId)
            return CommandResult<EditorFileResult>.Rejected(
                "player-not-connected",
                "The player is not connected to a server.");

        if (command.ExpectedServerId is not null
            && !string.Equals(command.ExpectedServerId, serverId.ToString(), StringComparison.Ordinal))
            return CommandResult<EditorFileResult>.Rejected(
                "server-changed",
                "The active server changed before the file operation could be applied.");

        if (!new WorkingDirectory(state).TryResolveFile(command.Path, out var path, out var error))
            return CommandResult<EditorFileResult>.Rejected("invalid-file-path", error);

        var server = state.Network.GetServer(serverId);
        if (command.Operation == EditorFileOperation.Read)
        {
            if (!state.FileSystem.TryReadFile(serverId, path, out var content) || content is null)
            {
                var message = state.FileSystem.DirectoryExists(serverId, path)
                    ? $"'{command.Path}' is a directory."
                    : $"File not found: {command.Path}";
                return CommandResult<EditorFileResult>.Rejected("file-not-found", message);
            }

            if (!state.FileSystem.TryGetFileTimes(serverId, path, out var fileTimes))
                return CommandResult<EditorFileResult>.Rejected("file-not-found", $"File not found: {command.Path}");

            return CommandResult<EditorFileResult>.Success(
                new EditorFileResult(serverId.ToString(), server.Hostname, path, content, fileTimes.Modified));
        }

        if (command.Operation != EditorFileOperation.Write)
            return CommandResult<EditorFileResult>.Rejected("invalid-file-operation", "The requested file operation is not supported.");

        if (command.Content is null)
            return CommandResult<EditorFileResult>.Rejected("missing-file-content", "File content cannot be null.");

        if (state.FileSystem.DirectoryExists(serverId, path))
            return CommandResult<EditorFileResult>.Rejected("path-is-directory", $"'{command.Path}' is a directory.");

        if (command.MustNotExist && command.ExpectedModifiedAt is not null)
            return CommandResult<EditorFileResult>.Rejected(
                "invalid-file-expectation",
                "A create-only write cannot also specify an expected modification timestamp.");

        if (command.MustNotExist && state.FileSystem.TryGetFileTimes(serverId, path, out _))
            return CommandResult<EditorFileResult>.Rejected(
                "file-already-exists",
                $"'{command.Path}' already exists. Choose a different path or confirm an overwrite.");

        if (command.ExpectedModifiedAt is { } expectedModifiedAt)
        {
            if (!state.FileSystem.TryGetFileTimes(serverId, path, out var currentFileTimes)
                || currentFileTimes.Modified != expectedModifiedAt)
                return CommandResult<EditorFileResult>.Rejected(
                    "file-changed",
                    $"'{command.Path}' has changed since it was opened. Reopen the file before saving.");
        }

        try
        {
            state.FileSystem.WriteFile(serverId, path, command.Content);
        }
        catch (ArgumentException exception)
        {
            return CommandResult<EditorFileResult>.Rejected("invalid-file-path", exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return CommandResult<EditorFileResult>.Rejected("file-write-failed", exception.Message);
        }

        if (!state.FileSystem.TryGetFileTimes(serverId, path, out var savedFileTimes))
            return CommandResult<EditorFileResult>.Rejected("file-write-failed", "The saved file could not be verified.");

        return CommandResult<EditorFileResult>.Success(
            new EditorFileResult(serverId.ToString(), server.Hostname, path, command.Content, savedFileTimes.Modified));
    }
}
