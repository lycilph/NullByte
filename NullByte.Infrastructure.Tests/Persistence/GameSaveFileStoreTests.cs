using System.Collections.Immutable;
using NullByte.Core.Persistence;
using NullByte.Infrastructure.Persistence;
using NullByte.Infrastructure.Tests.Infrastructure;

namespace NullByte.Infrastructure.Tests.Persistence;

public sealed class GameSaveFileStoreTests
{
    [Fact]
    public async Task SaveAndLoad_RoundTripsSnapshotAndCreatesDirectory()
    {
        using var directory = new TemporaryDirectory();
        var filePath = directory.GetFilePath("nested/save.json");
        var store = CreateStore(filePath);
        var snapshot = CreateSnapshot();

        await store.SaveAsync(snapshot);
        var restored = await store.LoadAsync();

        Assert.True(File.Exists(filePath));
        Assert.Equal(snapshot.CreatedAt, restored.CreatedAt);
        Assert.Equal(snapshot.PlayerMoney, restored.PlayerMoney);
        Assert.Equal(snapshot.ElapsedGameTime, restored.ElapsedGameTime);
        Assert.Equal(snapshot.SpeedMultiplier, restored.SpeedMultiplier);
        Assert.Equal(snapshot.Servers.ToArray(), restored.Servers.ToArray());
        Assert.Equal(snapshot.Connections.ToArray(), restored.Connections.ToArray());
    }

    [Fact]
    public async Task Save_WhenFileAlreadyExists_ReplacesItWithTheNewSnapshot()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.GetFilePath("save.json"));
        var original = CreateSnapshot();
        var replacement = original with { PlayerMoney = 9876m };

        await store.SaveAsync(original);
        await store.SaveAsync(replacement);

        var restored = await store.LoadAsync();

        Assert.Equal(replacement.PlayerMoney, restored.PlayerMoney);
        Assert.Equal(replacement.CreatedAt, restored.CreatedAt);
    }

    [Fact]
    public async Task Load_WhenSaveFileIsMissing_ThrowsFileNotFoundException()
    {
        using var directory = new TemporaryDirectory();
        Directory.CreateDirectory(directory.Path);
        var store = CreateStore(directory.GetFilePath("missing.json"));

        await Assert.ThrowsAsync<FileNotFoundException>(() => store.LoadAsync());
    }

    [Fact]
    public async Task Load_WhenSaveFileIsMalformed_ThrowsSaveFormatException()
    {
        using var directory = new TemporaryDirectory();
        var filePath = directory.GetFilePath("save.json");
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllTextAsync(filePath, "{ invalid json");

        var store = CreateStore(filePath);

        await Assert.ThrowsAsync<SaveFormatException>(() => store.LoadAsync());
    }

    [Fact]
    public async Task Save_WhenCancelledBeforeWriting_LeavesExistingSaveUnchanged()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.GetFilePath("save.json"));
        var original = CreateSnapshot();
        await store.SaveAsync(original);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => store.SaveAsync(original with { PlayerMoney = 1m }, cancellation.Token));

        var restored = await store.LoadAsync();

        Assert.Equal(original.PlayerMoney, restored.PlayerMoney);
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void Constructor_WhenPathIsRelative_ExposesAnAbsolutePath()
    {
        var store = CreateStore(Path.Combine(".", "save.json"));

        Assert.True(Path.IsPathFullyQualified(store.FilePath));
    }

    [Fact]
    public void GetDefaultFilePath_UsesPerUserApplicationDataDirectory()
    {
        var applicationDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        var filePath = GameSaveFileStore.GetDefaultFilePath();

        Assert.Equal(
            Path.GetFullPath(Path.Combine(applicationDataPath, "NullByte", "save.json")),
            filePath);
    }

    private static GameSaveFileStore CreateStore(string filePath) =>
        new(new GameSaveSerializer(), filePath);

    private static GameSaveSnapshot CreateSnapshot()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1234.50m,
            TimeSpan.FromMinutes(12),
            2,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId, "remote", 100m, 500m, 2, 3, 16, false)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)));
    }
}
