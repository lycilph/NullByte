using NullByte.Domain;
using NullByte.Domain.Files;
using NullByte.Domain.Facts;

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

        NullByte.Domain.Networking.ServerId serverId;
        string path;
        if (command.TargetServerId is { } targetGuid)
        {
            if (targetGuid == Guid.Empty)
                return CommandResult<EditorFileResult>.Rejected("server-not-found", "The server does not exist.");

            var targetId = new NullByte.Domain.Networking.ServerId(targetGuid);
            if (!state.Network.Contains(targetId))
                return CommandResult<EditorFileResult>.Rejected("server-not-found", "The server does not exist.");
            if (!state.Player.HasDiscoveredServer(targetId))
                return CommandResult<EditorFileResult>.Rejected("server-not-discovered", "The server has not been discovered.");

            if (command.ExpectedServerId is not null
                && !string.Equals(command.ExpectedServerId, targetGuid.ToString(), StringComparison.Ordinal))
                return CommandResult<EditorFileResult>.Rejected(
                    "server-changed",
                    "The active server changed before the file operation could be applied.");

            var rootRelative = command.Path.StartsWith('/') ? command.Path[1..] : command.Path;
            if (!VirtualPath.TryNormalizeFile(rootRelative, out path, out var targetError))
                return CommandResult<EditorFileResult>.Rejected("invalid-file-path", targetError);

            serverId = targetId;
        }
        else
        {
            if (state.Player.CurrentServerId is not { } currentServerId)
                return CommandResult<EditorFileResult>.Rejected(
                    "player-not-connected",
                    "The player is not connected to a server.");

            if (command.ExpectedServerId is not null
                && !string.Equals(command.ExpectedServerId, currentServerId.ToString(), StringComparison.Ordinal))
                return CommandResult<EditorFileResult>.Rejected(
                    "server-changed",
                    "The active server changed before the file operation could be applied.");

            if (!new WorkingDirectory(state).TryResolveFile(command.Path, out path, out var error))
                return CommandResult<EditorFileResult>.Rejected("invalid-file-path", error);

            serverId = currentServerId;
        }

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

        // This check runs on the game-state owner thread immediately before the write,
        // so a file created after the caller's initial lookup cannot be overwritten.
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

        var isNewFile = !state.FileSystem.TryGetFileTimes(serverId, path, out _);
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

        if (isNewFile)
            context.PublishFact(new FileCreatedFact(serverId.Value, server.Hostname, path, Path.GetFileName(path)));

        return CommandResult<EditorFileResult>.Success(
            new EditorFileResult(serverId.ToString(), server.Hostname, path, command.Content, savedFileTimes.Modified));
    }
}
