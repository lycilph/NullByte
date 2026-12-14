using NullByte.Domain;
using NullByte.Domain.Files;
using NullByte.Domain.Facts;
using NullByte.Domain.Networking;
using System.Collections.Immutable;

namespace NullByte.Core.Files;

public enum ServerFileOperationKind
{
    List,
    Read,
    Write,
    Delete,
    Move,
    Copy,
}

/// <summary>
/// A file operation against an explicit server. Paths are root-relative
/// virtual paths (the working directory only applies to the connected
/// server's terminal/editor operations). Used by script file APIs, which
/// address files on their host or another discovered server.
/// </summary>
public sealed record ServerFileCommand(
    ServerFileOperationKind Operation,
    Guid ServerId,
    string Path,
    string? Content = null,
    string? DestinationPath = null,
    Guid? DestinationServerId = null,
    ImmutableArray<string> Paths = default) : ICommand<ServerFileResult>;

/// <summary>
/// Outcome of a targeted file operation. <see cref="ServerId"/> is the
/// operation's server (the <b>destination</b> server for Copy, the source
/// server otherwise). <see cref="Entries"/> holds the recursive file list
/// for List and the copied paths for Copy; <see cref="Content"/> is set for
/// Read (and echoed for Write); <see cref="Path"/> is the normalized file
/// path involved, or the destination path for Move.
/// </summary>
public sealed record ServerFileResult(
    Guid ServerId,
    string? Path,
    ImmutableArray<string> Entries,
    string? Content);

public sealed class ServerFileCommandHandler : ICommandHandler<ServerFileCommand, ServerFileResult>
{
    public CommandResult<ServerFileResult> Handle(ServerFileCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.ServerId == Guid.Empty)
            return CommandResult<ServerFileResult>.Rejected("server-not-found", "The server does not exist.");

        var serverId = new ServerId(command.ServerId);
        if (!state.Network.Contains(serverId))
            return CommandResult<ServerFileResult>.Rejected("server-not-found", "The server does not exist.");
        if (!state.Player.HasDiscoveredServer(serverId))
            return CommandResult<ServerFileResult>.Rejected("server-not-discovered", "The server has not been discovered.");

        try
        {
            return command.Operation switch
            {
                ServerFileOperationKind.List => List(command, state, serverId),
                ServerFileOperationKind.Read => Read(command, state, serverId),
                ServerFileOperationKind.Write => Write(command, state, serverId, context),
                ServerFileOperationKind.Delete => Delete(command, state, serverId),
                ServerFileOperationKind.Move => Move(command, state, serverId),
                ServerFileOperationKind.Copy => Copy(command, state, serverId),
                _ => CommandResult<ServerFileResult>.Rejected("invalid-file-operation", "The requested file operation is not supported."),
            };
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return CommandResult<ServerFileResult>.Rejected("file-operation-failed", exception.Message);
        }
    }

    private static CommandResult<ServerFileResult> List(ServerFileCommand command, GameState state, ServerId serverId)
    {
        // Listing is whole-server (every file, recursive), so Path is not used.
        _ = command;
        var entries = state.FileSystem.ListFiles(serverId)
            .Order(StringComparer.Ordinal)
            .ToImmutableArray();
        return CommandResult<ServerFileResult>.Success(new ServerFileResult(serverId.Value, null, entries, null));
    }

    private static CommandResult<ServerFileResult> Read(
        ServerFileCommand command,
        GameState state,
        ServerId serverId)
    {
        if (!TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error);
        if (state.FileSystem.TryReadFile(serverId, path, out var content) && content is not null)
            return CommandResult<ServerFileResult>.Success(new ServerFileResult(serverId.Value, path, [], content));

        return state.FileSystem.DirectoryExists(serverId, path)
            ? CommandResult<ServerFileResult>.Rejected("path-is-directory", $"'{path}' is a directory.")
            : CommandResult<ServerFileResult>.Rejected("file-not-found", $"File not found: {path}");
    }

    private static CommandResult<ServerFileResult> Write(ServerFileCommand command, GameState state, ServerId serverId, CommandContext context)
    {
        if (!TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error);
        if (command.Content is null)
            return CommandResult<ServerFileResult>.Rejected("missing-file-content", "File content cannot be null.");
        if (state.FileSystem.DirectoryExists(serverId, path))
            return CommandResult<ServerFileResult>.Rejected("path-is-directory", $"'{path}' is a directory.");

        var isNewFile = !state.FileSystem.TryReadFile(serverId, path, out _);
        state.FileSystem.WriteFile(serverId, path, command.Content);
        if (isNewFile)
        {
            var hostname = state.Network.GetServer(serverId).Hostname;
            context.PublishFact(new FileCreatedFact(serverId.Value, hostname, path, Path.GetFileName(path)));
        }
        return CommandResult<ServerFileResult>.Success(new ServerFileResult(serverId.Value, path, [], command.Content));
    }

    private static CommandResult<ServerFileResult> Delete(ServerFileCommand command, GameState state, ServerId serverId)
    {
        if (!TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error);
        if (state.FileSystem.DeleteFile(serverId, path))
            return CommandResult<ServerFileResult>.Success(new ServerFileResult(serverId.Value, path, [], null));
        return state.FileSystem.DirectoryExists(serverId, path)
            ? CommandResult<ServerFileResult>.Rejected("path-is-directory", $"'{path}' is a directory.")
            : CommandResult<ServerFileResult>.Rejected("file-not-found", $"File not found: {path}");
    }

    private static CommandResult<ServerFileResult> Move(ServerFileCommand command, GameState state, ServerId serverId)
    {
        if (!TryNormalizeFile(command.Path, out var source, out var error))
            return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error);
        if (string.IsNullOrWhiteSpace(command.DestinationPath) ||
            !TryNormalizeFile(command.DestinationPath, out var destination, out error))
            return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error.Length > 0 ? error : "A destination path is required.");

        if (!state.FileSystem.TryReadFile(serverId, source, out _))
            return CommandResult<ServerFileResult>.Rejected("file-not-found", $"File not found: {source}");
        if (state.FileSystem.TryReadFile(serverId, destination, out _) || state.FileSystem.DirectoryExists(serverId, destination))
            return CommandResult<ServerFileResult>.Rejected("file-exists", $"A file or directory already exists at '{destination}'.");

        return state.FileSystem.MoveFile(serverId, source, destination)
            ? CommandResult<ServerFileResult>.Success(new ServerFileResult(serverId.Value, destination, [], null))
            : CommandResult<ServerFileResult>.Rejected("file-operation-failed", $"Could not move '{source}'.");
    }

    private static CommandResult<ServerFileResult> Copy(ServerFileCommand command, GameState state, ServerId serverId)
    {
        if (command.DestinationServerId is null)
            return CommandResult<ServerFileResult>.Rejected("invalid-file-operation", "A destination server is required for copy.");
        if (command.DestinationServerId.Value == Guid.Empty)
            return CommandResult<ServerFileResult>.Rejected("server-not-found", "The destination server does not exist.");
        var destinationGuid = command.DestinationServerId.Value;

        var destinationId = new ServerId(destinationGuid);
        if (!state.Network.Contains(destinationId))
            return CommandResult<ServerFileResult>.Rejected("server-not-found", "The destination server does not exist.");
        if (!state.Player.HasDiscoveredServer(destinationId))
            return CommandResult<ServerFileResult>.Rejected("server-not-discovered", "The destination server has not been discovered.");

        if (command.Paths.IsDefaultOrEmpty)
            return CommandResult<ServerFileResult>.Rejected("invalid-file-operation", "At least one file to copy is required.");

        // Pre-validate everything before writing any file: Domain CopyFiles
        // writes in order and continues past failures, so a conflict on the
        // second path would otherwise leave the first file copied while the
        // operation reports failure. Copying overwrites existing destination
        // files (scp-like semantics).
        var paths = new List<string>();
        foreach (var typed in command.Paths)
        {
            if (!TryNormalizeFile(typed, out var path, out var error))
                return CommandResult<ServerFileResult>.Rejected("invalid-file-path", error);
            if (!state.FileSystem.TryReadFile(serverId, path, out _))
                return CommandResult<ServerFileResult>.Rejected("file-not-found", $"File not found: {path}");
            if (state.FileSystem.DirectoryExists(destinationId, path))
                return CommandResult<ServerFileResult>.Rejected("path-is-directory", $"'{path}' is a directory on the destination server.");

            var blocker = VirtualPath.Ancestors(path)
                .FirstOrDefault(ancestor => state.FileSystem.TryReadFile(destinationId, ancestor, out _));
            if (blocker is not null)
                return CommandResult<ServerFileResult>.Rejected(
                    "file-operation-failed",
                    $"Cannot copy '{path}': '{blocker}' is a file on the destination server.");

            paths.Add(path);
        }

        return state.FileSystem.CopyFiles(serverId, destinationId, paths)
            ? CommandResult<ServerFileResult>.Success(new ServerFileResult(destinationId.Value, null, paths.ToImmutableArray(), null))
            : CommandResult<ServerFileResult>.Rejected("file-operation-failed", "Not all files were copied.");
    }

    private static bool TryNormalizeFile(string? path, out string normalized, out string error)
    {
        normalized = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(path))
        {
            error = "A file path is required.";
            return false;
        }

        return VirtualPath.TryNormalizeFile(path, out normalized, out error);
    }
}
