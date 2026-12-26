using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Runtime;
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
        IGameCommandContext context)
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

    public static CommandResult<string> Handle(WriteFileCommand command, Actor actor, IGameCommandContext context)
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

        var created = context.Files.WriteFile(serverId, resolved, command.Content);
        context.Emit(created
            ? new FileCreated(server.Hostname, resolved, false)
            : new FileModified(server.Hostname, resolved));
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
        IGameCommandContext context,
        string hostname,
        string path,
        FileRead fileRead)
    {
        var discovery = context.Content.FindDiscoveryForFile(hostname, path);
        if (discovery is null || !context.Chronicle.RecordDiscovery(discovery.Id))
            return;

        context.Emit(new DiscoveryRecorded(discovery.Id));
        if (context.Mode == ProgressionMode.Freeplay)
            return;

        var text = TemplateRenderer.Render(discovery.TextTemplate, fileRead);
        var entry = context.Chronicle.AddEntry(Lifetime.Permanent, discovery.Id, text);
        context.Emit(new NarrativeEntryAdded(entry.Id, entry.DefinitionId, entry.Text, entry.Lifetime));
    }

    public static DirectoryListingQueryResult? Handle(GetDirectoryListingQuery query, IGameQueryContext context)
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

    public static FileContentQueryResult? Handle(GetFileContentQuery query, IGameQueryContext context)
    {
        if (string.IsNullOrWhiteSpace(query.Hostname))
            return null;

        var server = context.Network.Find(query.Hostname);
        if (server is null || !context.Player.HasDiscovered(server.Id))
            return null;
        if (!VirtualPath.TryNormalizeFile(query.Path, out var path, out _))
            return null;
        if (!context.Files.TryReadFile(server.Id, path, out var content))
            return null;

        return new FileContentQueryResult(server.Hostname, path, content);
    }
}
