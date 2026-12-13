using NullByte.Domain;
using NullByte.Domain.Files;
using NullByte.Domain.Facts;
using System.Collections.Immutable;

namespace NullByte.Core.Files;

/// <summary>Executes file-management operations against the Domain virtual file system.</summary>
public sealed class FileOperationCommandHandler : ICommandHandler<FileOperationCommand, FileOperationResult>
{
    public CommandResult<FileOperationResult> Handle(FileOperationCommand command, GameState state, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);
        try
        {
            var output = Execute(command, state, context);
            return CommandResult<FileOperationResult>.Success(new FileOperationResult(output.ToImmutableArray()));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return CommandResult<FileOperationResult>.Success(new FileOperationResult([Describe(exception)]));
        }
    }

    private static List<string> Execute(FileOperationCommand command, GameState state, CommandContext context)
    {
        var args = command.Arguments;
        if (command.Operation == FileOperationKind.PrintWorkingDirectory)
            return ["/" + state.Player.CurrentDirectory];
        if (command.Operation == FileOperationKind.ChangeDirectory)
        {
            var typed = args.Length == 0 ? "/" : args[0];
            var working = new WorkingDirectory(state);
            return working.TryChange(typed, out var error) ? [] : [error];
        }
        if (state.Player.CurrentServerId is not { } serverId)
            return ["The player is not connected to a server."];
        var hostname = state.Network.GetServer(serverId).Hostname;
        var files = state.FileSystem;
        var workingDirectory = new WorkingDirectory(state);

        if (command.Operation == FileOperationKind.List)
        {
            var typed = args.Length == 0 ? "" : args[0];
            if (!workingDirectory.TryResolve(typed, out var path, out var error)) return [error];
            if (!files.TryListDirectory(serverId, path, out var entries))
                return files.TryReadFile(serverId, path, out _) ? [path] : [$"Directory not found: {(typed.Length > 0 ? typed : "/" + path)}"];
            if (entries.Count == 0) return [path.Length == 0 ? "No files on this server." : "The directory is empty."];
            return entries.Select(entry => entry.Kind == FileSystemEntryKind.Directory ? entry.Name + "/" : entry.Name).ToList();
        }
        if (command.Operation == FileOperationKind.Read)
        {
            var typed = args[0];
            if (!workingDirectory.TryResolveFile(typed, out var path, out var error)) return [error];
            if (files.TryReadFile(serverId, path, out var content))
            {
                context.PublishFact(new FileReadFact(
                    serverId.Value,
                    state.Network.GetServer(serverId).Hostname,
                    path,
                    Path.GetFileName(path)));
                return [content!];
            }
            return files.DirectoryExists(serverId, path) ? [$"{typed} is a directory."] : [$"File not found: {typed}"];
        }
        if (command.Operation == FileOperationKind.MakeDirectory)
        {
            var typed = args[0];
            if (!workingDirectory.TryResolve(typed, out var path, out var error)) return [error];
            if (path.Length == 0) return ["The root directory already exists."];
            if (files.TryReadFile(serverId, path, out _)) return [$"A file with that name already exists: {path}"];
            return files.CreateDirectory(serverId, path) ? [$"Created {path}/ on {hostname}."] : [$"Directory already exists: {path}"];
        }
        if (command.Operation == FileOperationKind.RemoveDirectory)
        {
            var typed = args[0];
            if (!workingDirectory.TryResolve(typed, out var path, out var error)) return [error];
            if (path.Length == 0) return ["The root directory cannot be deleted."];
            if (files.TryReadFile(serverId, path, out _)) return [$"{typed} is a file. Use 'rm' to delete it."];
            if (!files.DirectoryExists(serverId, path)) return [$"Directory not found: {typed}"];
            return files.DeleteDirectory(serverId, path) ? [$"Deleted {path}/."] : [$"Directory not empty: {typed}. Use 'rm -r {typed}' to delete it and everything in it."];
        }
        if (command.Operation == FileOperationKind.Remove)
        {
            var recursive = args.Any(IsRecursiveFlag);
            var targets = args.Where(argument => !IsRecursiveFlag(argument)).ToArray();
            if (targets.Length != 1) return ["Usage: rm [-r] <path>"];
            var typed = targets[0];
            if (!workingDirectory.TryResolve(typed, out var path, out var error)) return [error];
            if (path.Length == 0) return ["The root directory cannot be deleted."];
            if (files.DeleteFile(serverId, path)) return [$"Deleted {path}."];
            if (!files.DirectoryExists(serverId, path)) return [$"File not found: {typed}"];
            if (!recursive) return [$"{typed} is a directory. Use 'rm -r {typed}' to delete it and everything in it, or 'rmdir' if it is empty."];
            var count = files.ListFiles(serverId).Count(file => file.StartsWith(path + "/", StringComparison.Ordinal));
            files.DeleteDirectory(serverId, path, recursive: true);
            return [count == 0 ? $"Deleted {path}/." : $"Deleted {path}/ and the {count} file(s) in it."];
        }
        if (command.Operation == FileOperationKind.Move)
        {
            if (!workingDirectory.TryResolveFile(args[0], out var source, out var error) ||
                !workingDirectory.TryResolveFile(args[1], out var destination, out error)) return [error];
            var isFile = files.TryReadFile(serverId, source, out _);
            if (!isFile && !files.DirectoryExists(serverId, source)) return [$"File not found: {args[0]}"];
            if (files.TryReadFile(serverId, destination, out _)) return [$"File already exists: {destination}"];
            if (files.DirectoryExists(serverId, destination)) return [$"Directory already exists: {destination}"];
            var blocker = VirtualPath.Ancestors(destination).FirstOrDefault(ancestor => files.TryReadFile(serverId, ancestor, out _));
            if (blocker is not null) return [$"{blocker} is a file, not a directory."];
            if (!isFile && destination.StartsWith(source + "/", StringComparison.Ordinal)) return ["A directory cannot be moved into itself."];
            var moved = isFile ? files.MoveFile(serverId, source, destination) : files.MoveDirectory(serverId, source, destination);
            return [moved ? $"Moved {source} to {destination} on {hostname}." : $"Could not move {source}."];
        }
        if (command.Operation == FileOperationKind.CopyFile)
        {
            if (!workingDirectory.TryResolveFile(args[0], out var source, out var error)) return [error];
            if (!files.TryReadFile(serverId, source, out _))
                return files.DirectoryExists(serverId, source) ? [$"{args[0]} is a directory; copy copies files only."] : [$"File not found: {args[0]}"];
            if (!workingDirectory.TryResolve(args[1], out var destinationPath, out error)) return [error];
            // An existing directory destination (root included) keeps the source file name.
            var destination = files.DirectoryExists(serverId, destinationPath)
                ? (destinationPath.Length == 0 ? VirtualPath.Name(source) : destinationPath + "/" + VirtualPath.Name(source))
                : destinationPath;
            if (!VirtualPath.TryNormalizeFile(destination, out destination, out error)) return [error];
            if (files.TryReadFile(serverId, destination, out _)) return [$"File already exists: {destination}"];
            if (files.DirectoryExists(serverId, destination)) return [$"Directory already exists: {destination}"];
            var blocker = VirtualPath.Ancestors(destination).FirstOrDefault(ancestor => files.TryReadFile(serverId, ancestor, out _));
            if (blocker is not null) return [$"{blocker} is a file, not a directory."];
            return [files.CopyFile(serverId, source, destination) ? $"Copied {source} to {destination} on {hostname}." : $"Could not copy {source}."];
        }
        if (command.Operation == FileOperationKind.Copy)
        {
            var destination = state.Network.FindByHostname(args[^1]);
            if (destination is null) return [$"Unknown server: {args[^1]}"];
            var paths = new List<string>();
            foreach (var typed in args[..^1])
            {
                if (!workingDirectory.TryResolveFile(typed, out var path, out var error)) return [error];
                if (!files.TryReadFile(serverId, path, out var content) || content is null)
                    return files.DirectoryExists(serverId, path) ? [$"{typed} is a directory; scp copies files only."] : [$"File {typed} not found on {hostname}"];
                paths.Add(path);
            }
            return files.CopyFiles(serverId, destination.Id, paths)
                ? [$"Files {string.Join(',', paths)} copied to {destination.Hostname}"]
                : ["Not all files copied"];
        }
        return [];
    }

    private static bool IsRecursiveFlag(string argument) => argument is "-r" or "-R";

    private static string Describe(Exception exception)
    {
        var message = exception.Message;
        var index = message.IndexOf(" (Parameter '", StringComparison.Ordinal);
        return index >= 0 ? message[..index] : message;
    }
}
