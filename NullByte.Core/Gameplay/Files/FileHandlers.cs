using NullByte.Core.Contracts;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

internal static class FileHandlers
{
    public static CommandResult<string> Handle(
        ChangeDirectoryCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var hostname = context.Player.CurrentServer;
        if (!context.Files.DirectoryExists(hostname, resolved))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{resolved}' does not exist.");

        if (!string.Equals(context.Player.CurrentDirectory, resolved, StringComparison.Ordinal))
        {
            context.Player.CurrentDirectory = resolved;
            context.Emit(new WorkingDirectoryChanged(hostname, resolved));
        }

        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<FileContentView> Handle(
        ReadFileCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (!VirtualPath.TryResolveFile(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<FileContentView>.Rejected("invalid-path", error);

        var hostname = context.Player.CurrentServer;
        if (!context.Files.TryReadFile(hostname, resolved, out var content))
        {
            return CommandResult<FileContentView>.Rejected(
                "path-not-found",
                $"File '/{resolved}' does not exist.");
        }

        context.Emit(new FileRead(hostname, resolved));
        return CommandResult<FileContentView>.Success(new FileContentView(hostname, resolved, content));
    }

    public static CommandResult<string> Handle(WriteFileCommand command, Actor actor, IGameCommandContext context)
    {
        if (command.Content is null)
            return CommandResult<string>.Rejected("invalid-content", "File content is required.");
        if (!VirtualPath.TryResolveFile(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var hostname = context.Player.CurrentServer;
        if (context.Files.DirectoryExists(hostname, resolved))
            return CommandResult<string>.Rejected("path-is-directory", $"'{resolved}' is a directory.");
        if (context.Files.HasFileAncestor(hostname, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !context.Files.DirectoryExists(hostname, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        var created = context.Files.WriteFile(hostname, resolved, command.Content);
        context.Emit(created
            ? new FileCreated(hostname, resolved, false)
            : new FileModified(hostname, resolved));
        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<string> Handle(
        MakeDirectoryCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (resolved.Length == 0)
            return CommandResult<string>.Rejected("path-already-exists", "The root directory already exists.");

        var hostname = context.Player.CurrentServer;
        if (context.Files.DirectoryExists(hostname, resolved) || context.Files.FileExists(hostname, resolved))
            return CommandResult<string>.Rejected("path-already-exists", $"'{resolved}' already exists.");
        if (context.Files.HasFileAncestor(hostname, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !context.Files.DirectoryExists(hostname, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        context.Files.CreateDirectory(hostname, resolved);
        context.Emit(new FileCreated(hostname, resolved, true));
        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<string> Handle(
        DeletePathCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (resolved.Length == 0)
            return CommandResult<string>.Rejected("cannot-delete-root", "The root directory cannot be deleted.");
        if (context.Player.CurrentDirectory == resolved ||
            context.Player.CurrentDirectory.StartsWith(resolved + "/", StringComparison.Ordinal))
        {
            return CommandResult<string>.Rejected(
                "cannot-delete-current-directory",
                $"'{resolved}' contains the current working directory.");
        }

        var hostname = context.Player.CurrentServer;
        if (context.Files.FileExists(hostname, resolved))
        {
            context.Files.RemoveFile(hostname, resolved);
            context.Emit(new FileDeleted(hostname, resolved, false));
            return CommandResult<string>.Success(resolved);
        }

        if (context.Files.DirectoryExists(hostname, resolved))
        {
            if (!command.Recursive && context.Files.HasChildren(hostname, resolved))
            {
                return CommandResult<string>.Rejected(
                    "directory-not-empty",
                    $"Directory '{resolved}' is not empty. Use -r to delete it recursively.");
            }

            context.Files.RemoveDirectoryTree(hostname, resolved);
            context.Emit(new FileDeleted(hostname, resolved, true));
            return CommandResult<string>.Success(resolved);
        }

        return CommandResult<string>.Rejected("path-not-found", $"'{resolved}' does not exist.");
    }

    public static DirectoryListingView? Handle(GetDirectoryListingQuery query, IGameQueryContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Hostname))
            return null;
        if (!VirtualPath.TryNormalizeDirectory(query.Directory, out var directory, out _))
            return null;
        if (!context.Files.TryListDirectory(server.Hostname, directory, out var entries))
            return null;

        return new DirectoryListingView(
            server.Hostname,
            directory,
            entries
                .Select(entry => new DirectoryEntryView(entry.Name, entry.Kind == FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }

    public static FileContentView? Handle(GetFileContentQuery query, IGameQueryContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Hostname))
            return null;
        if (!VirtualPath.TryNormalizeFile(query.Path, out var path, out _))
            return null;
        if (!context.Files.TryReadFile(server.Hostname, path, out var content))
            return null;

        return new FileContentView(server.Hostname, path, content);
    }
}
