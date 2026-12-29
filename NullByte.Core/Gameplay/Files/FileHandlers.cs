using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

internal static partial class FileHandlers
{
    public static CommandResult<string> Handle(
        ChangeDirectoryCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var server = context.Network.Get(context.Player.CurrentServerId);
        var serverId = server.Id;
        if (!context.Files.DirectoryExists(serverId, resolved))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{resolved}' does not exist.");

        if (!string.Equals(context.Player.CurrentDirectory, resolved, StringComparison.Ordinal))
        {
            context.Player.CurrentDirectory = resolved;
            context.Emit(new WorkingDirectoryChanged(server.Hostname, resolved));
        }

        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<FileContentResult> Handle(
        ReadFileCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!VirtualPath.TryResolveFile(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<FileContentResult>.Rejected("invalid-path", error);

        var server = context.Network.Get(context.Player.CurrentServerId);
        var serverId = server.Id;
        if (!context.Files.TryReadFile(serverId, resolved, out var content))
        {
            return CommandResult<FileContentResult>.Rejected(
                "path-not-found",
                $"File '/{resolved}' does not exist.");
        }

        var fileRead = new FileRead(server.Hostname, resolved);
        context.Emit(fileRead);
        RecordDiscoveryOnRead(context, server.Hostname, resolved, fileRead);
        return CommandResult<FileContentResult>.Success(new FileContentResult(server.Hostname, resolved, content));
    }

    public static CommandResult<string> Handle(WriteFileCommand command, Actor actor, IGameContext context)
    {
        if (command.Content is null)
            return CommandResult<string>.Rejected("invalid-content", "File content is required.");
        if (!VirtualPath.TryResolveFile(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);

        var server = context.Network.Get(context.Player.CurrentServerId);
        var serverId = server.Id;
        if (context.Files.DirectoryExists(serverId, resolved))
            return CommandResult<string>.Rejected("path-is-directory", $"'{resolved}' is a directory.");
        if (context.Files.HasFileAncestor(serverId, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !context.Files.DirectoryExists(serverId, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        var written = context.Files.WriteFile(serverId, resolved, command.Content);
        context.Emit(written.Created
            ? new FileCreated(server.Hostname, resolved, false)
            : new FileModified(server.Hostname, resolved));
        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<string> Handle(
        MakeDirectoryCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!VirtualPath.TryResolveDirectory(context.Player.CurrentDirectory, command.Path, out var resolved, out var error))
            return CommandResult<string>.Rejected("invalid-path", error);
        if (resolved.Length == 0)
            return CommandResult<string>.Rejected("path-already-exists", "The root directory already exists.");

        var server = context.Network.Get(context.Player.CurrentServerId);
        var serverId = server.Id;
        if (context.Files.DirectoryExists(serverId, resolved) || context.Files.FileExists(serverId, resolved))
            return CommandResult<string>.Rejected("path-already-exists", $"'{resolved}' already exists.");
        if (context.Files.HasFileAncestor(serverId, resolved))
            return CommandResult<string>.Rejected("invalid-path", "A parent path component is a file.");

        var parent = VirtualPath.Parent(resolved) ?? string.Empty;
        if (parent.Length > 0 && !context.Files.DirectoryExists(serverId, parent))
            return CommandResult<string>.Rejected("directory-not-found", $"Directory '{parent}' does not exist.");

        context.Files.CreateDirectory(serverId, resolved);
        context.Emit(new FileCreated(server.Hostname, resolved, true));
        return CommandResult<string>.Success(resolved);
    }

    public static CommandResult<string> Handle(
        DeletePathCommand command,
        Actor actor,
        IGameContext context)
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

        var server = context.Network.Get(context.Player.CurrentServerId);
        var serverId = server.Id;
        if (context.Files.FileExists(serverId, resolved))
        {
            context.Files.RemoveFile(serverId, resolved);
            context.Emit(new FileDeleted(server.Hostname, resolved, false));
            return CommandResult<string>.Success(resolved);
        }

        if (context.Files.DirectoryExists(serverId, resolved))
        {
            if (!command.Recursive && context.Files.HasChildren(serverId, resolved))
                return CommandResult<string>.Rejected(
                    "directory-not-empty",
                    $"Directory '{resolved}' is not empty. Use -r to delete it recursively.");

            context.Files.RemoveDirectoryTree(serverId, resolved);
            context.Emit(new FileDeleted(server.Hostname, resolved, true));
            return CommandResult<string>.Success(resolved);
        }

        return CommandResult<string>.Rejected("path-not-found", $"'{resolved}' does not exist.");
    }

    private static void RecordDiscoveryOnRead(
        IGameContext context,
        string hostname,
        string path,
        FileRead fileRead)
    {
        var discovery = context.Content.FindDiscoveryForFile(hostname, path);
        if (discovery is null || !context.Chronicle.RecordDiscovery(discovery.Id))
            return;

        context.Emit(new DiscoveryRecorded(discovery.Id));
        if (context.Mode == GameMode.Freeplay)
            return;

        var text = TemplateRenderer.Render(discovery.TextTemplate, fileRead);
        var entry = context.Chronicle.AddEntry(Lifetime.Permanent, discovery.Id, text);
        context.Emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Lifetime));
    }

    public static DirectoryListingQueryResult? Handle(GetDirectoryListingQuery query, IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Id))
            return null;
        if (!VirtualPath.TryNormalizeDirectory(query.Directory, out var directory, out _))
            return null;
        if (!context.Files.TryListDirectory(server.Id, directory, out var entries))
            return null;

        return new DirectoryListingQueryResult(
            server.Hostname,
            directory,
            entries
                .Select(entry => new DirectoryEntryQueryResult(entry.Name, entry.Kind == FileSystemEntryKind.Directory))
                .ToImmutableArray());
    }

    public static FileContentQueryResult? Handle(GetFileContentQuery query, IGameContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Id))
            return null;
        if (!VirtualPath.TryNormalizeFile(query.Path, out var path, out _))
            return null;
        if (!context.Files.TryReadFile(server.Id, path, out var content) ||
            !context.Files.TryGetFileMetadata(server.Id, path, out var revision, out var modifiedAt))
        {
            return null;
        }

        return new FileContentQueryResult(server.Hostname, path, content)
        {
            Revision = revision,
            ModifiedAt = modifiedAt
        };
    }

    public static CommandResult<string> Handle(
        WriteServerFileCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(
                context,
                command.ServerId,
                out var server,
                out var rejectionCode,
                out var rejectionMessage))
        {
            return CommandResult<string>.Rejected(rejectionCode, rejectionMessage);
        }

        if (!VirtualPath.TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<string>.Rejected("invalid-file-path", error);
        if (command.Content is null)
            return CommandResult<string>.Rejected("missing-file-content", "File content cannot be null.");
        if (context.Files.DirectoryExists(server.Id, path))
            return CommandResult<string>.Rejected("path-is-directory", $"'{path}' is a directory.");
        if (context.Files.HasFileAncestor(server.Id, path))
            return CommandResult<string>.Rejected("file-operation-failed", "A parent path component is a file.");

        EnsureParentDirectoriesCreated(context, server, path);
        var written = context.Files.WriteFile(server.Id, path, command.Content);
        context.Emit(written.Created
            ? new FileCreated(server.Hostname, path, false)
            : new FileModified(server.Hostname, path));
        return CommandResult<string>.Success(path);
    }

    public static CommandResult<FileWriteResult> Handle(
        SaveServerFileCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(
                context,
                command.ServerId,
                out var server,
                out var rejectionCode,
                out var rejectionMessage))
        {
            return CommandResult<FileWriteResult>.Rejected(rejectionCode, rejectionMessage);
        }

        if (!VirtualPath.TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<FileWriteResult>.Rejected("invalid-file-path", error);
        if (command.Content is null)
            return CommandResult<FileWriteResult>.Rejected("missing-file-content", "File content cannot be null.");
        if (context.Files.DirectoryExists(server.Id, path))
            return CommandResult<FileWriteResult>.Rejected("path-is-directory", $"'{path}' is a directory.");
        if (context.Files.HasFileAncestor(server.Id, path))
        {
            return CommandResult<FileWriteResult>.Rejected(
                "file-operation-failed",
                "A parent path component is a file.");
        }

        var parent = VirtualPath.Parent(path) ?? string.Empty;
        if (parent.Length > 0 && !context.Files.DirectoryExists(server.Id, parent))
        {
            if (!command.CreateParents)
            {
                return CommandResult<FileWriteResult>.Rejected(
                    "directory-not-found",
                    $"Directory '{parent}' does not exist.");
            }
        }

        var exists = context.Files.TryGetFileMetadata(server.Id, path, out var currentRevision, out _);
        if (command.ExpectedRevision is { } expected)
        {
            if (!exists)
                return CommandResult<FileWriteResult>.Rejected("file-deleted", $"File '{path}' no longer exists.");
            if (expected != currentRevision)
            {
                return CommandResult<FileWriteResult>.Rejected(
                    "file-changed",
                    $"File '{path}' changed since it was opened. Reload it or use Save As.");
            }
        }

        if (command.CreateParents)
            EnsureParentDirectoriesCreated(context, server, path);

        var written = context.Files.WriteFile(server.Id, path, command.Content);
        context.Emit(written.Created
            ? new FileCreated(server.Hostname, path, false)
            : new FileModified(server.Hostname, path));
        return CommandResult<FileWriteResult>.Success(
            new FileWriteResult(server.Id, server.Hostname, path, written.Revision, written.ModifiedAt));
    }

    public static CommandResult<string> Handle(
        DeleteServerFileCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(
                context,
                command.ServerId,
                out var server,
                out var rejectionCode,
                out var rejectionMessage))
        {
            return CommandResult<string>.Rejected(rejectionCode, rejectionMessage);
        }

        if (!VirtualPath.TryNormalizeFile(command.Path, out var path, out var error))
            return CommandResult<string>.Rejected("invalid-file-path", error);
        if (context.Files.FileExists(server.Id, path))
        {
            context.Files.RemoveFile(server.Id, path);
            context.Emit(new FileDeleted(server.Hostname, path, false));
            return CommandResult<string>.Success(path);
        }

        if (context.Files.DirectoryExists(server.Id, path))
            return CommandResult<string>.Rejected("path-is-directory", $"'{path}' is a directory.");
        return CommandResult<string>.Rejected("file-not-found", $"File not found: {path}");
    }

    public static CommandResult<string> Handle(
        MoveServerFileCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(
                context,
                command.ServerId,
                out var server,
                out var rejectionCode,
                out var rejectionMessage))
        {
            return CommandResult<string>.Rejected(rejectionCode, rejectionMessage);
        }

        if (!VirtualPath.TryNormalizeFile(command.Path, out var source, out var error))
            return CommandResult<string>.Rejected("invalid-file-path", error);
        if (string.IsNullOrWhiteSpace(command.DestinationPath) ||
            !VirtualPath.TryNormalizeFile(command.DestinationPath, out var destination, out error))
        {
            return CommandResult<string>.Rejected(
                "invalid-file-path",
                error.Length > 0 ? error : "A destination path is required.");
        }

        if (!context.Files.FileExists(server.Id, source))
        {
            return context.Files.DirectoryExists(server.Id, source)
                ? CommandResult<string>.Rejected("path-is-directory", $"'{source}' is a directory.")
                : CommandResult<string>.Rejected("file-not-found", $"File not found: {source}");
        }

        if (context.Files.FileExists(server.Id, destination) ||
            context.Files.DirectoryExists(server.Id, destination))
        {
            return CommandResult<string>.Rejected(
                "file-exists",
                $"A file or directory already exists at '{destination}'.");
        }

        if (context.Files.HasFileAncestor(server.Id, destination))
            return CommandResult<string>.Rejected("file-operation-failed", "A parent path component is a file.");

        context.Files.TryReadFile(server.Id, source, out var content);
        EnsureParentDirectoriesCreated(context, server, destination);
        context.Files.RemoveFile(server.Id, source);
        context.Files.WriteFile(server.Id, destination, content);
        context.Emit(new FileDeleted(server.Hostname, source, false));
        context.Emit(new FileCreated(server.Hostname, destination, false));
        return CommandResult<string>.Success(destination);
    }

    public static CommandResult<ImmutableArray<string>> Handle(
        CopyServerFilesCommand command,
        Actor actor,
        IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(
                context,
                command.SourceServerId,
                out var sourceServer,
                out var sourceRejectionCode,
                out var sourceRejectionMessage))
        {
            return CommandResult<ImmutableArray<string>>.Rejected(sourceRejectionCode, sourceRejectionMessage);
        }

        if (!ServerTargetResolver.TryResolveById(
                context,
                command.DestinationServerId,
                out var destinationServer,
                out var destinationRejectionCode,
                out var destinationRejectionMessage))
        {
            return CommandResult<ImmutableArray<string>>.Rejected(destinationRejectionCode, destinationRejectionMessage);
        }

        if (command.Paths.IsDefaultOrEmpty)
        {
            return CommandResult<ImmutableArray<string>>.Rejected(
                "invalid-file-operation",
                "At least one file to copy is required.");
        }

        var normalizedPaths = new List<string>(command.Paths.Length);
        foreach (var requestedPath in command.Paths)
        {
            if (!VirtualPath.TryNormalizeFile(requestedPath, out var path, out var error))
                return CommandResult<ImmutableArray<string>>.Rejected("invalid-file-path", error);
            if (!context.Files.FileExists(sourceServer.Id, path))
            {
                return context.Files.DirectoryExists(sourceServer.Id, path)
                    ? CommandResult<ImmutableArray<string>>.Rejected("path-is-directory", $"'{path}' is a directory.")
                    : CommandResult<ImmutableArray<string>>.Rejected("file-not-found", $"File not found: {path}");
            }

            if (context.Files.DirectoryExists(destinationServer.Id, path))
            {
                return CommandResult<ImmutableArray<string>>.Rejected(
                    "path-is-directory",
                    $"'{path}' is a directory on the destination server.");
            }

            if (context.Files.HasFileAncestor(destinationServer.Id, path))
            {
                return CommandResult<ImmutableArray<string>>.Rejected(
                    "file-operation-failed",
                    $"Cannot copy '{path}': a parent path component is a file on the destination server.");
            }

            normalizedPaths.Add(path);
        }

        foreach (var path in normalizedPaths)
        {
            context.Files.TryReadFile(sourceServer.Id, path, out var content);
            EnsureParentDirectoriesCreated(context, destinationServer, path);
            var written = context.Files.WriteFile(destinationServer.Id, path, content);
            context.Emit(written.Created
                ? new FileCreated(destinationServer.Hostname, path, false)
                : new FileModified(destinationServer.Hostname, path));
        }

        return CommandResult<ImmutableArray<string>>.Success(normalizedPaths.ToImmutableArray());
    }

    public static ServerFilesQueryResult? Handle(GetServerFilesQuery query, IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(context, query.ServerId, out var server, out _, out _))
            return null;

        return new ServerFilesQueryResult(
            server.Id,
            server.Hostname,
            context.Files.ListFiles(server.Id).ToImmutableArray());
    }

    public static ServerFileContentQueryResult? Handle(GetServerFileContentQuery query, IGameContext context)
    {
        if (!ServerTargetResolver.TryResolveById(context, query.ServerId, out var server, out _, out _))
            return null;
        if (!VirtualPath.TryNormalizeFile(query.Path, out var path, out _))
            return null;
        if (!context.Files.TryReadFile(server.Id, path, out var content) ||
            !context.Files.TryGetFileMetadata(server.Id, path, out var revision, out var modifiedAt))
        {
            return null;
        }

        return new ServerFileContentQueryResult(server.Id, server.Hostname, path, content)
        {
            Revision = revision,
            ModifiedAt = modifiedAt
        };
    }

    private static void EnsureParentDirectoriesCreated(IGameContext context, ServerState server, string path)
    {
        foreach (var ancestor in VirtualPath.Ancestors(path))
        {
            if (context.Files.DirectoryExists(server.Id, ancestor))
                continue;
            context.Files.CreateDirectory(server.Id, ancestor);
            context.Emit(new FileCreated(server.Hostname, ancestor, true));
        }
    }
}
