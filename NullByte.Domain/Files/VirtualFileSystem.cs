using NullByte.Domain.Networking;

namespace NullByte.Domain.Files;

public enum FileChangeKind { Created, Changed, Deleted }
public enum FileSystemEntryKind { Directory, File }
public readonly record struct FileChange(ServerId ServerId, string Path, FileChangeKind Kind, bool IsDirectory = false);
public readonly record struct FileTimes(DateTimeOffset Created, DateTimeOffset Modified);
public readonly record struct FileSystemEntry(string Name, FileSystemEntryKind Kind);

/// <summary>In-memory per-server files and directories. This type never accesses the host file system.</summary>
public sealed class VirtualFileSystem
{
    private sealed record FileEntry(string Content, DateTimeOffset Created, DateTimeOffset Modified);
    private sealed class ServerFiles
    {
        public Dictionary<string, FileEntry> Files { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Directories { get; } = new(StringComparer.Ordinal);
    }

    private readonly Dictionary<ServerId, ServerFiles> servers = [];
    private readonly TimeProvider timeProvider;
    public event Action<FileChange>? Changed;

    public VirtualFileSystem(TimeProvider? timeProvider = null) => this.timeProvider = timeProvider ?? TimeProvider.System;

    public IReadOnlyList<string> ListFiles(ServerId serverId) => Find(serverId)?.Files.Keys.Order(StringComparer.Ordinal).ToArray() ?? [];
    public IReadOnlyList<string> ListDirectories(ServerId serverId) => Find(serverId)?.Directories.Order(StringComparer.Ordinal).ToArray() ?? [];

    public bool TryListDirectory(ServerId serverId, string directory, out IReadOnlyList<FileSystemEntry> entries)
    {
        directory = VirtualPath.NormalizeDirectory(directory);
        var server = Find(serverId);
        if (directory.Length > 0 && (server is null || !server.Directories.Contains(directory)))
        {
            entries = [];
            return false;
        }
        var children = new List<FileSystemEntry>();
        if (server is not null)
        {
            children.AddRange(server.Directories.Where(path => VirtualPath.Parent(path) == directory)
                .Select(path => new FileSystemEntry(VirtualPath.Name(path), FileSystemEntryKind.Directory)));
            children.AddRange(server.Files.Keys.Where(path => VirtualPath.Parent(path) == directory)
                .Select(path => new FileSystemEntry(VirtualPath.Name(path), FileSystemEntryKind.File)));
        }
        entries = children.OrderBy(item => item.Kind).ThenBy(item => item.Name, StringComparer.Ordinal).ToArray();
        return true;
    }

    public bool DirectoryExists(ServerId serverId, string path)
    {
        path = VirtualPath.NormalizeDirectory(path);
        return path.Length == 0 || (Find(serverId)?.Directories.Contains(path) ?? false);
    }

    public bool TryReadFile(ServerId serverId, string path, out string? content)
    {
        path = VirtualPath.NormalizeFile(path);
        if (Find(serverId) is { } server && server.Files.TryGetValue(path, out var file))
        {
            content = file.Content;
            return true;
        }
        content = null;
        return false;
    }

    public bool TryGetFileTimes(ServerId serverId, string path, out FileTimes times)
    {
        path = VirtualPath.NormalizeFile(path);
        if (Find(serverId) is { } server && server.Files.TryGetValue(path, out var file))
        {
            times = new(file.Created, file.Modified);
            return true;
        }
        times = default;
        return false;
    }

    public void WriteFile(ServerId serverId, string path, string content)
    {
        path = VirtualPath.NormalizeFile(path);
        ArgumentNullException.ThrowIfNull(content);
        var server = GetOrCreate(serverId);
        if (server.Directories.Contains(path)) throw new InvalidOperationException($"'{path}' is a directory.");
        EnsureParents(serverId, server, path);
        var now = timeProvider.GetUtcNow();
        if (server.Files.TryGetValue(path, out var existing))
        {
            var modified = now > existing.Modified ? now : existing.Modified.AddMilliseconds(1);
            server.Files[path] = existing with { Content = content, Modified = modified };
            Raise(serverId, path, FileChangeKind.Changed);
        }
        else
        {
            server.Files.Add(path, new(content, now, now));
            Raise(serverId, path, FileChangeKind.Created);
        }
    }

    public bool DeleteFile(ServerId serverId, string path)
    {
        path = VirtualPath.NormalizeFile(path);
        if (Find(serverId) is not { } server || !server.Files.Remove(path)) return false;
        Raise(serverId, path, FileChangeKind.Deleted);
        return true;
    }

    public bool MoveFile(ServerId serverId, string source, string destination)
    {
        source = VirtualPath.NormalizeFile(source);
        destination = VirtualPath.NormalizeFile(destination);
        if (Find(serverId) is not { } server || !server.Files.TryGetValue(source, out var entry)) return false;
        if (source == destination) return true;
        if (server.Files.ContainsKey(destination) || server.Directories.Contains(destination) || HasFileAncestor(server, destination)) return false;
        EnsureParents(serverId, server, destination);
        server.Files.Add(destination, entry);
        server.Files.Remove(source);
        Raise(serverId, source, FileChangeKind.Deleted);
        Raise(serverId, destination, FileChangeKind.Created);
        return true;
    }

    public bool CopyFile(ServerId serverId, string source, string destination)
    {
        source = VirtualPath.NormalizeFile(source);
        destination = VirtualPath.NormalizeFile(destination);
        if (Find(serverId) is not { } server || !server.Files.TryGetValue(source, out var entry)) return false;
        if (source == destination) return true;
        if (server.Files.ContainsKey(destination) || server.Directories.Contains(destination) || HasFileAncestor(server, destination)) return false;
        WriteFile(serverId, destination, entry.Content);
        return true;
    }

    public bool CopyFiles(ServerId sourceServerId, ServerId destinationServerId, IReadOnlyList<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var success = true;
        foreach (var path in paths)
        {
            if (!TryReadFile(sourceServerId, path, out var content) || content is null) { success = false; continue; }
            try { WriteFile(destinationServerId, path, content); }
            catch (InvalidOperationException) { success = false; }
        }
        return success;
    }

    public bool CreateDirectory(ServerId serverId, string path)
    {
        path = VirtualPath.NormalizeDirectory(path);
        if (path.Length == 0) return false;
        var server = GetOrCreate(serverId);
        if (server.Files.ContainsKey(path)) throw new InvalidOperationException($"'{path}' is a file.");
        if (server.Directories.Contains(path)) return false;
        EnsureParents(serverId, server, path);
        server.Directories.Add(path);
        Raise(serverId, path, FileChangeKind.Created, true);
        return true;
    }

    public bool DeleteDirectory(ServerId serverId, string path, bool recursive = false)
    {
        path = VirtualPath.NormalizeDirectory(path);
        if (path.Length == 0) throw new ArgumentException("The root directory cannot be deleted.", nameof(path));
        if (Find(serverId) is not { } server || !server.Directories.Contains(path)) return false;
        var prefix = path + "/";
        var files = server.Files.Keys.Where(item => item.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        var directories = server.Directories.Where(item => item.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        if (!recursive && (files.Length > 0 || directories.Length > 0)) return false;
        foreach (var file in files) server.Files.Remove(file);
        foreach (var directory in directories) server.Directories.Remove(directory);
        server.Directories.Remove(path);

        // Publish every removed descendant so open editor documents are invalidated too.
        foreach (var file in files) Raise(serverId, file, FileChangeKind.Deleted);
        foreach (var directory in directories.OrderByDescending(item => item.Length))
            Raise(serverId, directory, FileChangeKind.Deleted, true);
        Raise(serverId, path, FileChangeKind.Deleted, true);
        return true;
    }

    public bool MoveDirectory(ServerId serverId, string source, string destination)
    {
        source = VirtualPath.NormalizeDirectory(source);
        destination = VirtualPath.NormalizeDirectory(destination);
        if (source.Length == 0 || destination.Length == 0) throw new ArgumentException("The root directory cannot be moved or replaced.");
        if (Find(serverId) is not { } server || !server.Directories.Contains(source)) return false;
        if (source == destination) return true;
        var prefix = source + "/";
        if (destination.StartsWith(prefix, StringComparison.Ordinal) || server.Files.ContainsKey(destination) ||
            server.Directories.Contains(destination) || HasFileAncestor(server, destination)) return false;
        string Moved(string path) => destination + path[source.Length..];
        var files = server.Files.Where(file => file.Key.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        var directories = server.Directories.Where(directory => directory.StartsWith(prefix, StringComparison.Ordinal)).ToArray();
        foreach (var path in files.Select(file => file.Key).Concat(directories))
            _ = VirtualPath.NormalizeDirectory(Moved(path));
        EnsureParents(serverId, server, destination);
        server.Directories.Remove(source);
        foreach (var directory in directories) server.Directories.Remove(directory);
        foreach (var file in files) server.Files.Remove(file.Key);
        server.Directories.Add(destination);
        foreach (var directory in directories) server.Directories.Add(Moved(directory));
        foreach (var file in files) server.Files.Add(Moved(file.Key), file.Value);
        // Notify every moved path, not only the top-level directory, so editors
        // with nested files open can invalidate their old URIs and refresh at the new ones.
        Raise(serverId, source, FileChangeKind.Deleted, true);
        foreach (var directory in directories.OrderByDescending(item => item.Length))
            Raise(serverId, directory, FileChangeKind.Deleted, true);
        foreach (var file in files) Raise(serverId, file.Key, FileChangeKind.Deleted);
        Raise(serverId, destination, FileChangeKind.Created, true);
        foreach (var directory in directories)
            Raise(serverId, Moved(directory), FileChangeKind.Created, true);
        foreach (var file in files) Raise(serverId, Moved(file.Key), FileChangeKind.Created);
        return true;
    }

    public void RestoreFile(ServerId serverId, string path, string content, DateTimeOffset created, DateTimeOffset modified)
    {
        path = VirtualPath.NormalizeFile(path);
        ArgumentNullException.ThrowIfNull(content);
        if (modified < created) throw new ArgumentException("The modification time cannot be earlier than the creation time.", nameof(modified));
        var server = GetOrCreate(serverId);
        if (server.Directories.Contains(path)) throw new InvalidOperationException($"'{path}' is a directory.");
        EnsureParents(serverId, server, path, false);
        server.Files[path] = new(content, created, modified);
    }

    public void RestoreDirectory(ServerId serverId, string path)
    {
        path = VirtualPath.NormalizeDirectory(path);
        if (path.Length == 0) return;
        var server = GetOrCreate(serverId);
        if (server.Files.ContainsKey(path)) throw new InvalidOperationException($"'{path}' is a file.");
        EnsureParents(serverId, server, path, false);
        server.Directories.Add(path);
    }

    private ServerFiles? Find(ServerId id) => servers.GetValueOrDefault(id);
    private ServerFiles GetOrCreate(ServerId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("A server ID cannot be empty.", nameof(id));
        if (!servers.TryGetValue(id, out var result)) servers.Add(id, result = new ServerFiles());
        return result;
    }
    private static bool HasFileAncestor(ServerFiles server, string path) => VirtualPath.Ancestors(path).Any(server.Files.ContainsKey);
    private void EnsureParents(ServerId id, ServerFiles server, string path, bool notify = true)
    {
        var ancestors = VirtualPath.Ancestors(path).ToArray();
        foreach (var ancestor in ancestors)
            if (server.Files.ContainsKey(ancestor)) throw new InvalidOperationException($"'{ancestor}' is a file.");
        foreach (var ancestor in ancestors)
            if (server.Directories.Add(ancestor) && notify) Raise(id, ancestor, FileChangeKind.Created, true);
    }
    private void Raise(ServerId id, string path, FileChangeKind kind, bool directory = false) => Changed?.Invoke(new(id, path, kind, directory));
}
