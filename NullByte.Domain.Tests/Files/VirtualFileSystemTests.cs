using NullByte.Domain.Files;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain.Tests.Files;

public sealed class VirtualFileSystemTests
{
    private static readonly ServerId Server = new(Guid.NewGuid());

    [Fact]
    public void WriteFile_StateWithMissingParents_CreatesParentsAndTracksTimes()
    {
        var files = new VirtualFileSystem();
        var changes = new List<FileChange>();
        files.Changed += changes.Add;

        files.WriteFile(Server, "tools/net/a.txt", "one");
        Assert.Equal(new[] { "tools", "tools/net" }, files.ListDirectories(Server));
        Assert.True(files.TryGetFileTimes(Server, "tools/net/a.txt", out var times));
        Assert.Equal(times.Created, times.Modified);
        Assert.Equal(3, changes.Count);
        files.WriteFile(Server, "tools/net/a.txt", "two");
        Assert.True(files.TryGetFileTimes(Server, "tools/net/a.txt", out var changed));
        Assert.True(changed.Modified > times.Modified);
        Assert.Equal(FileChangeKind.Changed, changes[^1].Kind);
    }

    [Fact]
    public void TryListDirectory_StateWithMixedChildren_SortsDirectoriesFirst()
    {
        var files = new VirtualFileSystem();
        files.WriteFile(Server, "z.txt", "z");
        files.CreateDirectory(Server, "empty");
        files.WriteFile(Server, "a.txt", "a");

        Assert.True(files.TryListDirectory(Server, "", out var entries));
        Assert.Equal(new[] { "empty", "a.txt", "z.txt" }, entries.Select(item => item.Name));
        Assert.Equal(FileSystemEntryKind.Directory, entries[0].Kind);
        Assert.False(files.TryListDirectory(Server, "missing", out _));
    }

    [Fact]
    public void DeleteDirectory_StateWithChildren_RequiresRecursiveAndPreservesEmptyDirectories()
    {
        var files = new VirtualFileSystem();
        files.CreateDirectory(Server, "empty");
        files.CreateDirectory(Server, "tree/blank");
        files.WriteFile(Server, "tree/a.txt", "a");

        Assert.False(files.DeleteDirectory(Server, "tree"));
        Assert.True(files.DirectoryExists(Server, "empty"));
        Assert.True(files.DeleteDirectory(Server, "tree", recursive: true));
        Assert.Empty(files.ListFiles(Server));
        Assert.Equal(new[] { "empty" }, files.ListDirectories(Server));
    }

    [Fact]
    public void MoveDirectory_StateWithTree_MovesContentsAndRejectsSelfNesting()
    {
        var files = new VirtualFileSystem();
        files.WriteFile(Server, "old/nested/a.txt", "data");

        Assert.False(files.MoveDirectory(Server, "old", "old/new"));
        Assert.True(files.MoveDirectory(Server, "old", "new/tree"));
        Assert.True(files.TryReadFile(Server, "new/tree/nested/a.txt", out var content));
        Assert.Equal("data", content);
        Assert.Equal(new[] { "new", "new/tree", "new/tree/nested" }, files.ListDirectories(Server));
    }

    [Fact]
    public void DeleteDirectory_WhenRecursive_PublishesChangesForEveryRemovedDescendant()
    {
        var files = new VirtualFileSystem();
        var changes = new List<FileChange>();
        files.Changed += changes.Add;
        files.WriteFile(Server, "tree/nested/a.txt", "data");
        changes.Clear();

        Assert.True(files.DeleteDirectory(Server, "tree", recursive: true));

        Assert.Contains(changes, change => change == new FileChange(Server, "tree/nested/a.txt", FileChangeKind.Deleted));
        Assert.Contains(changes, change => change == new FileChange(Server, "tree/nested", FileChangeKind.Deleted, true));
        Assert.Contains(changes, change => change == new FileChange(Server, "tree", FileChangeKind.Deleted, true));
    }

    [Fact]
    public void MoveDirectory_WhenMovingTree_PublishesOldAndNewPathsForOpenDocuments()
    {
        var files = new VirtualFileSystem();
        var changes = new List<FileChange>();
        files.Changed += changes.Add;
        files.WriteFile(Server, "old/nested/a.txt", "data");
        changes.Clear();

        Assert.True(files.MoveDirectory(Server, "old", "new"));

        Assert.Contains(changes, change => change == new FileChange(Server, "old/nested/a.txt", FileChangeKind.Deleted));
        Assert.Contains(changes, change => change == new FileChange(Server, "new/nested/a.txt", FileChangeKind.Created));
    }

    [Fact]
    public void CopyFile_StateWithExistingSource_CopiesContentCreatesParentsAndLeavesSource()
    {
        var files = new VirtualFileSystem();
        var changes = new List<FileChange>();
        files.Changed += changes.Add;
        files.WriteFile(Server, "tools/a.txt", "data");

        Assert.True(files.CopyFile(Server, "tools/a.txt", "archive/2026/b.txt"));
        Assert.True(files.TryReadFile(Server, "archive/2026/b.txt", out var copy));
        Assert.Equal("data", copy);
        Assert.True(files.TryReadFile(Server, "tools/a.txt", out var source));
        Assert.Equal("data", source);
        Assert.Equal(new[] { "archive", "archive/2026", "tools" }, files.ListDirectories(Server));
        Assert.Contains(changes, change => change == new FileChange(Server, "archive/2026/b.txt", FileChangeKind.Created));
    }

    [Fact]
    public void CopyFile_StateWithExistingDestinationOrMissingSource_ReturnsFalseWithoutOverwriting()
    {
        var files = new VirtualFileSystem();
        files.WriteFile(Server, "a.txt", "original");
        files.WriteFile(Server, "b.txt", "existing");
        files.CreateDirectory(Server, "folder");
        files.WriteFile(Server, "blocker", "file");

        Assert.False(files.CopyFile(Server, "a.txt", "b.txt"));
        Assert.True(files.TryReadFile(Server, "b.txt", out var destination));
        Assert.Equal("existing", destination);
        Assert.False(files.CopyFile(Server, "a.txt", "folder"));
        Assert.False(files.CopyFile(Server, "a.txt", "blocker/nested.txt"));
        Assert.False(files.CopyFile(Server, "missing.txt", "c.txt"));
        Assert.False(files.TryReadFile(Server, "c.txt", out _));
    }

    [Fact]
    public void Paths_StateWithLegacyLimits_RejectsInvalidSegmentsLengthAndDepth()
    {
        Assert.False(VirtualPath.TryNormalizeDirectory("a//b", out _, out var segmentError));
        Assert.StartsWith("Path segments must be simple names", segmentError);
        Assert.False(VirtualPath.TryNormalizeDirectory(new string('x', VirtualPath.MaxLength + 1), out _, out var lengthError));
        Assert.Contains("256", lengthError);
        Assert.False(VirtualPath.TryNormalizeDirectory(string.Join('/', Enumerable.Repeat("d", 9)), out _, out var depthError));
        Assert.Contains("8 levels", depthError);
        Assert.True(PathResolver.TryResolve("tools", "../../..", out var root, out _));
        Assert.Equal("", root);
    }

    [Fact]
    public void WorkingDirectory_StateAcrossSwitchAndDeletion_ResetsToRoot()
    {
        var first = new ServerId(Guid.NewGuid());
        var second = new ServerId(Guid.NewGuid());
        var network = new Network();
        network.AddServer(new Server(first, "home", 0, 0, 1, 1, 1));
        network.AddServer(new Server(second, "remote", 0, 0, 1, 1, 1));
        var player = new Player(0, first);
        player.DiscoverServer(second);
        var state = new GameState(player, network, DateTimeOffset.UnixEpoch);
        var work = new WorkingDirectory(state);
        state.FileSystem.CreateDirectory(first, "tools/net");
        Assert.True(work.TryChange("tools/net", out _));
        state.FileSystem.DeleteDirectory(first, "tools", recursive: true);
        Assert.Equal("", work.Current);
        state.FileSystem.CreateDirectory(first, "tools");
        Assert.True(work.TryChange("tools", out _));
        player.ConnectToServer(second);
        Assert.Equal("", work.Current);
    }
}
