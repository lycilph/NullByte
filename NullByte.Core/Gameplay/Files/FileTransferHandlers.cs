using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

internal static partial class FileHandlers
{
    public static CommandResult<string> Handle(RemoveDirectoryCommand command, Actor actor, IGameContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var path, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        var id = context.Player.CurrentServerId;
        if (context.Files.FileExists(id, path))
            return CommandResult<string>.Rejected("path-is-file", $"'{path}' is a file. Use 'rm' to delete it.");
        return Handle(new DeletePathCommand(command.Path), actor, context);
    }

    public static CommandResult<string> Handle(CopyFileCommand command, Actor actor, IGameContext context)
    {
        var cwd = context.Player.CurrentDirectory;
        if (!VirtualPath.TryResolveFile(cwd, command.Source, out var source, out var error) ||
            !VirtualPath.TryResolveDirectory(cwd, command.Destination, out var destination, out error))
            return CommandResult<string>.Rejected("invalid-path", error);
        var server = context.Network.Get(context.Player.CurrentServerId);
        var id = server.Id;
        if (!context.Files.TryReadFile(id, source, out var content))
            return CommandResult<string>.Rejected("file-not-found", $"Source file '{source}' does not exist.");
        if (context.Files.DirectoryExists(id, destination))
            destination = destination.Length == 0 ? VirtualPath.Name(source) : destination + "/" + VirtualPath.Name(source);
        if (!VirtualPath.TryNormalizeFile(destination, out destination, out error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (context.Files.FileExists(id, destination) || context.Files.DirectoryExists(id, destination))
            return CommandResult<string>.Rejected("path-already-exists", $"'{destination}' already exists.");
        if (context.Files.HasFileAncestor(id, destination))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        EnsureParentDirectoriesCreated(context, server, destination);
        context.Files.WriteFile(id, destination, content);
        context.Emit(new FileCreated(server.Hostname, destination, false));
        return CommandResult<string>.Success(destination);
    }

    public static CommandResult<string> Handle(MovePathCommand command, Actor actor, IGameContext context)
    {
        var cwd = context.Player.CurrentDirectory;
        if (!VirtualPath.TryResolveDirectory(cwd, command.Source, out var source, out var error) ||
            !VirtualPath.TryResolveDirectory(cwd, command.Destination, out var destination, out error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (source.Length == 0 || destination.Length == 0)
            return CommandResult<string>.Rejected("invalid-path", "The root directory cannot be moved or replaced.");
        var server = context.Network.Get(context.Player.CurrentServerId);
        var id = server.Id;
        if (context.Files.FileExists(id, source))
            return Handle(new MoveServerFileCommand(id, source, destination), actor, context);
        if (!context.Files.DirectoryExists(id, source))
            return CommandResult<string>.Rejected("path-not-found", $"'{source}' does not exist.");
        if (context.Files.FileExists(id, destination) || context.Files.DirectoryExists(id, destination))
            return CommandResult<string>.Rejected("path-already-exists", $"'{destination}' already exists.");
        if (destination.StartsWith(source + "/", StringComparison.Ordinal))
            return CommandResult<string>.Rejected("invalid-path", "A directory cannot be moved into itself.");
        if (cwd == source || cwd.StartsWith(source + "/", StringComparison.Ordinal))
            return CommandResult<string>.Rejected("cannot-move-current-directory", "The source contains the current working directory.");
        if (context.Files.HasFileAncestor(id, destination))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var (files, directories) = context.Files.CaptureHost(id);
        var prefix = source + "/";
        var movedFiles = files.Where(file => file.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        var movedDirectories = directories.Where(directory => directory.Path == source ||
            directory.Path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        string Moved(string path) => destination + path[source.Length..];
        foreach (var path in movedFiles.Select(file => file.Path).Concat(movedDirectories.Select(directory => directory.Path)))
        {
            if (!VirtualPath.TryNormalizeDirectory(Moved(path), out _, out error))
                return CommandResult<string>.Rejected("invalid-path", error);
        }

        EnsureParentDirectoriesCreated(context, server, destination);
        context.Files.MoveDirectory(id, source, destination);
        foreach (var file in movedFiles)
            context.Emit(new FileDeleted(server.Hostname, file.Path, false));
        foreach (var directory in movedDirectories.OrderByDescending(item => item.Path.Length))
            context.Emit(new FileDeleted(server.Hostname, directory.Path, true));
        foreach (var directory in movedDirectories.OrderBy(item => item.Path.Length))
            context.Emit(new FileCreated(server.Hostname, Moved(directory.Path), true));
        foreach (var file in movedFiles)
            context.Emit(new FileCreated(server.Hostname, Moved(file.Path), false));
        return CommandResult<string>.Success(destination);
    }

    public static CommandResult<ImmutableArray<string>> Handle(
        CopyToServerCommand command, Actor actor, IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(command.Hostname))
            return CommandResult<ImmutableArray<string>>.Rejected("server-not-found", "A server hostname is required.");
        if (!ServerTargetResolver.TryResolve(context, command.Hostname, out var destination, out var code, out var message))
            return CommandResult<ImmutableArray<string>>.Rejected(code, message);
        if (command.Paths.IsDefaultOrEmpty)
            return CommandResult<ImmutableArray<string>>.Rejected("invalid-file-operation", "At least one file to copy is required.");
        var paths = ImmutableArray.CreateBuilder<string>(command.Paths.Length);
        foreach (var path in command.Paths)
        {
            if (!VirtualPath.TryResolveFile(context.Player.CurrentDirectory, path, out var resolved, out var error))
                return CommandResult<ImmutableArray<string>>.Rejected("invalid-path", error);
            paths.Add(resolved);
        }
        return Handle(new CopyServerFilesCommand(context.Player.CurrentServerId, destination.Id, paths.ToImmutable()), actor, context);
    }
}
