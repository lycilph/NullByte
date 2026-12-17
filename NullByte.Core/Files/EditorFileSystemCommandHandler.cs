using NullByte.Domain;
using NullByte.Domain.Files;
using NullByte.Domain.Networking;

namespace NullByte.Core.Files;

/// <summary>Executes external-editor filesystem mutations on the game-state owner thread.</summary>
public sealed class EditorFileSystemCommandHandler : ICommandHandler<EditorFileSystemCommand, EditorFileSystemResult>
{
    public CommandResult<EditorFileSystemResult> Handle(
        EditorFileSystemCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (!Enum.IsDefined(command.Operation))
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-operation", "The requested filesystem operation is not supported.");
        if (string.IsNullOrWhiteSpace(command.Path))
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", "A path is required.");
        if (command.TargetServerId == Guid.Empty)
            return CommandResult<EditorFileSystemResult>.Rejected("server-not-found", "The server does not exist.");

        var serverId = new ServerId(command.TargetServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<EditorFileSystemResult>.Rejected("server-not-found", "The server does not exist.");
        if (!state.Player.HasDiscoveredServer(serverId))
            return CommandResult<EditorFileSystemResult>.Rejected("server-not-discovered", "The server has not been discovered.");

        var files = state.FileSystem;
        var hostname = state.Network.GetServer(serverId).Hostname;
        return command.Operation switch
        {
            EditorFileSystemOperation.CreateDirectory => CreateDirectory(command, serverId, hostname, files),
            EditorFileSystemOperation.Delete => Delete(command, serverId, hostname, files),
            EditorFileSystemOperation.Move => Move(command, serverId, hostname, files),
            _ => CommandResult<EditorFileSystemResult>.Rejected("invalid-file-operation", "The requested filesystem operation is not supported.")
        };
    }

    private static CommandResult<EditorFileSystemResult> CreateDirectory(
        EditorFileSystemCommand command, ServerId serverId, string hostname, VirtualFileSystem files)
    {
        if (!VirtualPath.TryNormalizeDirectory(command.Path, out var path, out var error))
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", error);
        if (path.Length == 0)
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", "The root directory already exists.");
        if (files.TryReadFile(serverId, path, out _))
            return CommandResult<EditorFileSystemResult>.Rejected("file-already-exists", $"A file already exists at '{path}'.");
        if (files.DirectoryExists(serverId, path))
            return CommandResult<EditorFileSystemResult>.Rejected("directory-already-exists", $"The directory '{path}' already exists.");

        try
        {
            files.CreateDirectory(serverId, path);
            return Success(serverId, hostname, path, null, true);
        }
        catch (ArgumentException exception)
        {
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return CommandResult<EditorFileSystemResult>.Rejected("file-system-conflict", exception.Message);
        }
    }

    private static CommandResult<EditorFileSystemResult> Delete(
        EditorFileSystemCommand command, ServerId serverId, string hostname, VirtualFileSystem files)
    {
        if (command.Path is "/" or "")
            return CommandResult<EditorFileSystemResult>.Rejected("root-directory-forbidden", "The server root directory cannot be deleted.");
        if (!VirtualPath.TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", error);

        if (files.DeleteFile(serverId, path))
            return Success(serverId, hostname, path, null, false);

        if (!files.DirectoryExists(serverId, path))
            return CommandResult<EditorFileSystemResult>.Rejected("file-not-found", $"No file or directory exists at '{path}'.");
        if (path.Length == 0)
            return CommandResult<EditorFileSystemResult>.Rejected("root-directory-forbidden", "The server root directory cannot be deleted.");
        if (!files.DeleteDirectory(serverId, path, command.Recursive))
            return CommandResult<EditorFileSystemResult>.Rejected(
                "directory-not-empty",
                $"Directory '{path}' is not empty. Request recursive deletion to remove its contents.");

        return Success(serverId, hostname, path, null, true);
    }

    private static CommandResult<EditorFileSystemResult> Move(
        EditorFileSystemCommand command, ServerId serverId, string hostname, VirtualFileSystem files)
    {
        if (command.Path is "/" or "")
            return CommandResult<EditorFileSystemResult>.Rejected("root-directory-forbidden", "The server root directory cannot be moved.");
        if (string.IsNullOrWhiteSpace(command.DestinationPath))
            return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", "A destination path is required.");

        var isFile = VirtualPath.TryNormalizeFile(command.Path, out var sourceFile, out _)
            && files.TryReadFile(serverId, sourceFile, out _);
        var sourceDirectory = string.Empty;
        var isDirectory = !isFile
            && VirtualPath.TryNormalizeDirectory(command.Path, out sourceDirectory, out _)
            && files.DirectoryExists(serverId, sourceDirectory);
        if (!isFile && !isDirectory)
            return CommandResult<EditorFileSystemResult>.Rejected("file-not-found", $"No file or directory exists at '{command.Path}'.");

        string source;
        string destination;
        if (isFile)
        {
            source = sourceFile;
            if (!VirtualPath.TryNormalizeFile(command.DestinationPath, out destination, out var error))
                return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", error);
        }
        else
        {
            source = sourceDirectory;
            if (!VirtualPath.TryNormalizeDirectory(command.DestinationPath, out destination, out var destinationError))
                return CommandResult<EditorFileSystemResult>.Rejected("invalid-file-path", destinationError);
            if (source.Length == 0 || destination.Length == 0)
                return CommandResult<EditorFileSystemResult>.Rejected("root-directory-forbidden", "The root directory cannot be moved or replaced.");
            if (destination.StartsWith(source + "/", StringComparison.Ordinal))
                return CommandResult<EditorFileSystemResult>.Rejected("move-into-self", "A directory cannot be moved into itself.");
        }

        if (source == destination)
            return Success(serverId, hostname, source, destination, isDirectory);

        if (files.TryReadFile(serverId, destination, out _) || files.DirectoryExists(serverId, destination))
            return CommandResult<EditorFileSystemResult>.Rejected("destination-already-exists", $"The destination '{destination}' already exists. Existing files and directories are never overwritten.");

        var blocker = VirtualPath.Ancestors(destination).FirstOrDefault(ancestor => files.TryReadFile(serverId, ancestor, out _));
        if (blocker is not null)
            return CommandResult<EditorFileSystemResult>.Rejected("path-is-file", $"'{blocker}' is a file, not a directory.");

        var moved = isFile
            ? files.MoveFile(serverId, source, destination)
            : files.MoveDirectory(serverId, source, destination);
        return moved
            ? Success(serverId, hostname, source, destination, isDirectory)
            : CommandResult<EditorFileSystemResult>.Rejected(
                "destination-already-exists",
                $"Could not move '{source}' to '{destination}'. The destination may already exist.");
    }

    private static CommandResult<EditorFileSystemResult> Success(
        ServerId serverId, string hostname, string path, string? destination, bool isDirectory) =>
        CommandResult<EditorFileSystemResult>.Success(
            new EditorFileSystemResult(serverId.ToString(), hostname, path, destination, isDirectory));
}
