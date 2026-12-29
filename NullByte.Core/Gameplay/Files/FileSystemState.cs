using NullByte.Core.Gameplay.Network;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Files;

internal enum FileSystemEntryKind
{
    Directory,
    File
}

internal readonly record struct FileSystemEntry(string Name, FileSystemEntryKind Kind);

internal readonly record struct FileWriteOutcome(bool Created, FileRevision Revision, DateTimeOffset ModifiedAt);

/// <summary>In-memory per-server files and directories. Never touches the host file system.</summary>
internal sealed class FileSystemState : IFileSystemStateView
{
    private sealed record StoredFile(string Content, FileRevision Revision, DateTimeOffset ModifiedAt);

    private sealed class ServerFiles
    {
        public Dictionary<string, StoredFile> Files { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Directories { get; } = new(StringComparer.Ordinal);
    }

    private static long nextRevision;

    private readonly Dictionary<ServerId, ServerFiles> servers = [];
    private readonly TimeProvider timeProvider;

    public FileSystemState(TimeProvider? timeProvider = null)
    {
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public void WriteInitialFile(ServerId serverId, string path, string content)
    {
        var normalized = VirtualPath.NormalizeFile(path);
        var server = GetOrCreate(serverId);
        EnsureParentDirectories(server, normalized);
        server.Files[normalized] = NewStoredFile(content);
    }

    public bool FileExists(ServerId serverId, string path) =>
        Find(serverId)?.Files.ContainsKey(path) ?? false;

    public IReadOnlyList<string> ListFiles(ServerId serverId) =>
        Find(serverId) is { } server
            ? server.Files.Keys.Order(StringComparer.Ordinal).ToArray()
            : [];

    public bool DirectoryExists(ServerId serverId, string path) =>
        path.Length == 0 || (Find(serverId)?.Directories.Contains(path) ?? false);

    public bool HasFileAncestor(ServerId serverId, string path)
    {
        var server = Find(serverId);
        return server is not null && VirtualPath.Ancestors(path).Any(server.Files.ContainsKey);
    }

    public bool TryReadFile(ServerId serverId, string path, out string content)
    {
        if (Find(serverId) is { } server && server.Files.TryGetValue(path, out var stored))
        {
            content = stored.Content;
            return true;
        }

        content = string.Empty;
        return false;
    }

    public bool TryGetFileMetadata(ServerId serverId, string path, out FileRevision revision, out DateTimeOffset modifiedAt)
    {
        if (Find(serverId) is { } server && server.Files.TryGetValue(path, out var stored))
        {
            revision = stored.Revision;
            modifiedAt = stored.ModifiedAt;
            return true;
        }

        revision = default;
        modifiedAt = default;
        return false;
    }

    public bool TryListDirectory(ServerId serverId, string directory, out IReadOnlyList<FileSystemEntry> entries)
    {
        if (!DirectoryExists(serverId, directory))
        {
            entries = [];
            return false;
        }

        var children = new List<FileSystemEntry>();
        if (Find(serverId) is { } server)
        {
            children.AddRange(server.Directories
                .Where(path => VirtualPath.Parent(path) == directory)
                .Select(path => new FileSystemEntry(VirtualPath.Name(path), FileSystemEntryKind.Directory)));
            children.AddRange(server.Files.Keys
                .Where(path => VirtualPath.Parent(path) == directory)
                .Select(path => new FileSystemEntry(VirtualPath.Name(path), FileSystemEntryKind.File)));
        }

        entries = children
            .OrderBy(item => item.Kind)
            .ThenBy(item => item.Name, StringComparer.Ordinal)
            .ToArray();
        return true;
    }

    public FileWriteOutcome WriteFile(ServerId serverId, string path, string content)
    {
        var server = GetOrCreate(serverId);
        var created = !server.Files.ContainsKey(path);
        var stored = NewStoredFile(content);
        server.Files[path] = stored;
        return new FileWriteOutcome(created, stored.Revision, stored.ModifiedAt);
    }

    public void CreateDirectory(ServerId serverId, string path)
    {
        var server = GetOrCreate(serverId);
        EnsureParentDirectories(server, path);
        server.Directories.Add(path);
    }

    public bool RemoveFile(ServerId serverId, string path) =>
        Find(serverId) is { } server && server.Files.Remove(path);

    // The caller validates the destination and all resulting paths before moving the tree.
    public void MoveDirectory(ServerId serverId, string source, string destination)
    {
        var server = GetOrCreate(serverId);
        var prefix = source + "/";
        var directories = server.Directories.Where(path => path == source ||
            path.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        var files = server.Files.Where(pair => pair.Key.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        EnsureParentDirectories(server, destination);
        foreach (var directory in directories)
            server.Directories.Remove(directory);
        foreach (var file in files)
            server.Files.Remove(file.Key);
        foreach (var directory in directories)
            server.Directories.Add(destination + directory[source.Length..]);
        foreach (var file in files)
            server.Files.Add(destination + file.Key[source.Length..], NewStoredFile(file.Value.Content));
    }

    public bool HasChildren(ServerId serverId, string directory)
    {
        if (Find(serverId) is not { } server)
            return false;
        if (directory.Length == 0)
            return server.Files.Count > 0 || server.Directories.Count > 0;

        var prefix = directory + "/";
        return server.Files.Keys.Any(path => path.StartsWith(prefix, StringComparison.Ordinal)) ||
            server.Directories.Any(path => path.StartsWith(prefix, StringComparison.Ordinal));
    }

    public void RemoveDirectoryTree(ServerId serverId, string directory)
    {
        if (Find(serverId) is not { } server)
            return;

        var prefix = directory + "/";
        foreach (var file in server.Files.Keys.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            server.Files.Remove(file);
        foreach (var child in server.Directories.Where(path => path == directory ||
            path.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
        {
            server.Directories.Remove(child);
        }
    }

    internal static void ValidateSnapshot(
        ImmutableArray<SnapshotFile> files,
        ImmutableArray<SnapshotDirectory> directories,
        SnapshotValidationContext context)
    {
        if (files.IsDefault)
            throw new ArgumentException("Save snapshot is missing file state.");
        if (directories.IsDefault)
            throw new ArgumentException("Save snapshot is missing directory state.");

        var directoryKeys = new HashSet<string>(StringComparer.Ordinal);
        var fileKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var directory in directories)
        {
            if (directory is null)
                throw new ArgumentException("Save snapshot contains a null directory entry.");
            if (!directory.ServerId.IsValid || !context.TryGetServerDefinition(directory.ServerId, out _))
                throw new ArgumentException($"Save snapshot directory references unknown server '{directory.ServerId}'.");
            if (string.IsNullOrEmpty(directory.Path) ||
                !VirtualPath.TryNormalizeDirectory(directory.Path, out var normalized, out _) ||
                !string.Equals(normalized, directory.Path, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Save snapshot contains invalid directory path '{directory.Path}'.");
            }
            if (!directoryKeys.Add(Key(directory.ServerId, directory.Path)))
                throw new ArgumentException($"Save snapshot contains duplicate directory '{directory.ServerId}:{directory.Path}'.");
        }

        foreach (var file in files)
        {
            if (file is null)
                throw new ArgumentException("Save snapshot contains a null file entry.");
            if (!file.ServerId.IsValid || !context.TryGetServerDefinition(file.ServerId, out _))
                throw new ArgumentException($"Save snapshot file references unknown server '{file.ServerId}'.");
            if (file.Path is null ||
                !VirtualPath.TryNormalizeFile(file.Path, out var normalized, out _) ||
                !string.Equals(normalized, file.Path, StringComparison.Ordinal))
            {
                throw new ArgumentException($"Save snapshot contains invalid file path '{file.Path}'.");
            }
            if (file.Content is null)
                throw new ArgumentException($"Save snapshot file '{file.ServerId}:{file.Path}' is missing content.");
            var key = Key(file.ServerId, file.Path);
            if (!fileKeys.Add(key))
                throw new ArgumentException($"Save snapshot contains duplicate file '{file.ServerId}:{file.Path}'.");
            if (directoryKeys.Contains(key))
                throw new ArgumentException($"Save snapshot uses '{file.ServerId}:{file.Path}' as both a file and a directory.");
        }

        foreach (var file in files)
        {
            var prefix = Key(file.ServerId, file.Path) + "/";
            if (directoryKeys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)) ||
                fileKeys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)))
            {
                throw new ArgumentException(
                    $"Save snapshot file '{file.ServerId}:{file.Path}' conflicts with a descendant path.");
            }
        }
    }

    public ImmutableArray<SnapshotFile> CaptureFiles() =>
        servers
            .OrderBy(pair => pair.Key.Value)
            .SelectMany(pair => pair.Value.Files
                .OrderBy(file => file.Key, StringComparer.Ordinal)
                .Select(file => new SnapshotFile(pair.Key, file.Key, file.Value.Content)))
            .ToImmutableArray();

    public ImmutableArray<SnapshotDirectory> CaptureDirectories() =>
        servers
            .OrderBy(pair => pair.Key.Value)
            .SelectMany(pair => pair.Value.Directories
                .OrderBy(directory => directory, StringComparer.Ordinal)
                .Select(directory => new SnapshotDirectory(pair.Key, directory)))
            .ToImmutableArray();

    public (ImmutableArray<SnapshotFile> Files, ImmutableArray<SnapshotDirectory> Directories) CaptureHost(ServerId serverId)
    {
        if (Find(serverId) is not { } server)
            return ([], []);

        return (
            server.Files
                .OrderBy(file => file.Key, StringComparer.Ordinal)
                .Select(file => new SnapshotFile(serverId, file.Key, file.Value.Content))
                .ToImmutableArray(),
            server.Directories
                .OrderBy(directory => directory, StringComparer.Ordinal)
                .Select(directory => new SnapshotDirectory(serverId, directory))
                .ToImmutableArray());
    }

    public void ReplaceHost(
        ServerId serverId,
        ImmutableArray<SnapshotDirectory> directories,
        ImmutableArray<SnapshotFile> files)
    {
        if (!serverId.IsValid)
            throw new ArgumentException("A server ID is required.", nameof(serverId));
        servers.Remove(serverId);

        var server = GetOrCreate(serverId);
        foreach (var directory in directories)
        {
            EnsureParentDirectories(server, directory.Path);
            server.Directories.Add(directory.Path);
        }

        foreach (var file in files)
        {
            EnsureParentDirectories(server, file.Path);
            server.Files[file.Path] = NewStoredFile(file.Content);
        }
    }

    public void Restore(ImmutableArray<SnapshotDirectory> directories, ImmutableArray<SnapshotFile> files)
    {
        foreach (var directory in directories)
        {
            var server = GetOrCreate(directory.ServerId);
            EnsureParentDirectories(server, directory.Path);
            server.Directories.Add(directory.Path);
        }

        foreach (var file in files)
        {
            var server = GetOrCreate(file.ServerId);
            EnsureParentDirectories(server, file.Path);
            server.Files[file.Path] = NewStoredFile(file.Content);
        }
    }

    private StoredFile NewStoredFile(string content) =>
        new(content, new FileRevision(Interlocked.Increment(ref nextRevision)), timeProvider.GetUtcNow());

    private ServerFiles? Find(ServerId serverId) =>
        servers.TryGetValue(serverId, out var server) ? server : null;

    private ServerFiles GetOrCreate(ServerId serverId)
    {
        if (!servers.TryGetValue(serverId, out var server))
        {
            server = new ServerFiles();
            servers.Add(serverId, server);
        }

        return server;
    }

    private static void EnsureParentDirectories(ServerFiles server, string path)
    {
        foreach (var ancestor in VirtualPath.Ancestors(path))
            server.Directories.Add(ancestor);
    }

    private static string Key(ServerId serverId, string path) =>
        serverId.ToString() + "\0" + path;
}
