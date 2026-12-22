using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<string> Handle(ChangeDirectoryCommand command, Actor actor)
    {
        if (!VirtualPath.TryResolveDirectory(state.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var hostname = state.Player.CurrentServer;
        if (!state.Files.DirectoryExists(hostname, resolved))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{resolved}' does not exist.");

        if (!string.Equals(state.Player.CurrentDirectory, resolved, StringComparison.Ordinal))
        {
            state.Player.CurrentDirectory = resolved;
            Emit(new WorkingDirectoryChanged(hostname, resolved));
        }

        return CommandResult<string>.Success(resolved);
    }

    private CommandResult<FileContentView> Handle(ReadFileCommand command, Actor actor)
    {
        if (!VirtualPath.TryResolveFile(state.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<FileContentView>.Rejected("invalid-path", error);

        var hostname = state.Player.CurrentServer;
        if (!state.Files.TryReadFile(hostname, resolved, out var content))
        {
            return CommandResult<FileContentView>.Rejected(
                "path-not-found",
                $"File '/{resolved}' does not exist.");
        }

        Emit(new FileRead(hostname, resolved));
        return CommandResult<FileContentView>.Success(new FileContentView(hostname, resolved, content));
    }

    private CommandResult<string> Handle(WriteFileCommand command, Actor actor)
    {
        if (command.Content is null)
            return CommandResult<string>.Rejected("invalid-content", "File content is required.");
        if (!VirtualPath.TryResolveFile(state.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var hostname = state.Player.CurrentServer;
        if (state.Files.DirectoryExists(hostname, resolved))
            return CommandResult<string>.Rejected("path-is-directory", $"'{resolved}' is a directory.");
        if (state.Files.HasFileAncestor(hostname, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !state.Files.DirectoryExists(hostname, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        var created = state.Files.WriteFile(hostname, resolved, command.Content);
        Emit(created
            ? new FileCreated(hostname, resolved, false)
            : new FileModified(hostname, resolved));
        return CommandResult<string>.Success(resolved);
    }

    private CommandResult<string> Handle(MakeDirectoryCommand command, Actor actor)
    {
        if (!VirtualPath.TryResolveDirectory(state.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (resolved.Length == 0)
            return CommandResult<string>.Rejected("path-already-exists", "The root directory already exists.");

        var hostname = state.Player.CurrentServer;
        if (state.Files.DirectoryExists(hostname, resolved) || state.Files.FileExists(hostname, resolved))
            return CommandResult<string>.Rejected("path-already-exists", $"'{resolved}' already exists.");
        if (state.Files.HasFileAncestor(hostname, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !state.Files.DirectoryExists(hostname, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        state.Files.CreateDirectory(hostname, resolved);
        Emit(new FileCreated(hostname, resolved, true));
        return CommandResult<string>.Success(resolved);
    }

    private CommandResult<string> Handle(DeletePathCommand command, Actor actor)
    {
        if (!VirtualPath.TryResolveDirectory(state.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (resolved.Length == 0)
            return CommandResult<string>.Rejected("cannot-delete-root", "The root directory cannot be deleted.");
        if (state.Player.CurrentDirectory == resolved ||
            state.Player.CurrentDirectory.StartsWith(resolved + "/", StringComparison.Ordinal))
        {
            return CommandResult<string>.Rejected(
                "cannot-delete-current-directory",
                $"'{resolved}' contains the current working directory.");
        }

        var hostname = state.Player.CurrentServer;
        if (state.Files.FileExists(hostname, resolved))
        {
            state.Files.RemoveFile(hostname, resolved);
            Emit(new FileDeleted(hostname, resolved, false));
            return CommandResult<string>.Success(resolved);
        }

        if (state.Files.DirectoryExists(hostname, resolved))
        {
            if (!command.Recursive && state.Files.HasChildren(hostname, resolved))
                return CommandResult<string>.Rejected("directory-not-empty", $"Directory '{resolved}' is not empty. Use -r to delete it recursively.");

            state.Files.RemoveDirectoryTree(hostname, resolved);
            Emit(new FileDeleted(hostname, resolved, true));
            return CommandResult<string>.Success(resolved);
        }

        return CommandResult<string>.Rejected("path-not-found", $"'{resolved}' does not exist.");
    }

    private DirectoryListingView? Handle(GetDirectoryListingQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = state.Network.Find(query.Hostname);
        if (server is null || !state.Player.HasDiscovered(server.Hostname))
            return null;
        if (!VirtualPath.TryNormalizeDirectory(query.Directory, out var directory, out _))
            return null;
        if (!state.Files.TryListDirectory(server.Hostname, directory, out var entries))
            return null;

        return new DirectoryListingView(
            server.Hostname,
            directory,
            entries
                .Select(entry => new DirectoryEntryView(entry.Name, entry.Kind == FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }

    private FileContentView? Handle(GetFileContentQuery query)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = state.Network.Find(query.Hostname);
        if (server is null || !state.Player.HasDiscovered(server.Hostname))
            return null;
        if (!VirtualPath.TryNormalizeFile(query.Path, out var path, out _))
            return null;
        if (!state.Files.TryReadFile(server.Hostname, path, out var content))
            return null;

        return new FileContentView(server.Hostname, path, content);
    }
}
