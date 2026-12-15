using NullByte.Infrastructure.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Infrastructure.Tests.Persistence;

public sealed class FileGameSaveSlotStoreTests
{
    [Fact]
    public async Task SaveAndLoad_NamedSlot_RoundTripsSnapshot()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var snapshot = CreateSnapshot();

        await store.SaveAsync("first run", snapshot, TestContext.Current.CancellationToken);
        var restored = await store.LoadAsync("first run", TestContext.Current.CancellationToken);

        Assert.Equal(snapshot.PlayerMoney, restored.PlayerMoney);
        Assert.Equal(snapshot.ElapsedGameTime, restored.ElapsedGameTime);
        Assert.Equal(snapshot.Servers.ToArray(), restored.Servers.ToArray());
        Assert.True(File.Exists(Path.Combine(directory.Path, "first run.json")));
        Assert.False(File.Exists(Path.Combine(directory.Path, "first run.json.bak")));
    }

    [Fact]
    public async Task Save_WhenSlotAlreadyExists_ReplacesOnlyThatSlotAndBacksUpPreviousVersion()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var original = CreateSnapshot();
        var replacement = original with { PlayerMoney = 9876m };
        var cancellationToken = TestContext.Current.CancellationToken;

        await store.SaveAsync("alpha", original, cancellationToken);
        await store.SaveAsync("beta", original, cancellationToken);
        await store.SaveAsync("alpha", replacement, cancellationToken);

        Assert.Equal(replacement.PlayerMoney, (await store.LoadAsync("alpha", cancellationToken)).PlayerMoney);
        Assert.Equal(original.PlayerMoney, (await store.LoadAsync("beta", cancellationToken)).PlayerMoney);

        var backupJson = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "alpha.json.bak"),
            cancellationToken);
        var backup = new GameSaveSerializer().Deserialize(backupJson);
        Assert.Equal(original.PlayerMoney, backup.PlayerMoney);
    }

    [Fact]
    public async Task Save_WhenSlotIsOverwrittenMultipleTimes_KeepsOnlyImmediatelyPreviousVersion()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var original = CreateSnapshot();
        var second = original with { PlayerMoney = 2000m };
        var third = original with { PlayerMoney = 3000m };
        var cancellationToken = TestContext.Current.CancellationToken;

        await store.SaveAsync("alpha", original, cancellationToken);
        await store.SaveAsync("alpha", second, cancellationToken);
        await store.SaveAsync("alpha", third, cancellationToken);

        Assert.Equal(third.PlayerMoney, (await store.LoadAsync("alpha", cancellationToken)).PlayerMoney);

        var backupJson = await File.ReadAllTextAsync(
            Path.Combine(directory.Path, "alpha.json.bak"),
            cancellationToken);
        var backup = new GameSaveSerializer().Deserialize(backupJson);
        Assert.Equal(second.PlayerMoney, backup.PlayerMoney);
    }

    [Fact]
    public async Task List_ReturnsNamedSlotsAndAutosaveWithMetadata()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var cancellationToken = TestContext.Current.CancellationToken;
        var snapshot = CreateSnapshot();

        await store.SaveAsync("manual", snapshot, cancellationToken);
        await store.SaveAsync(FileGameSaveSlotStore.AutosaveSlotName, snapshot, cancellationToken);
        await store.SaveAsync("manual", snapshot with { PlayerMoney = 2000m }, cancellationToken);

        var slots = await store.ListAsync(cancellationToken);

        Assert.Equal(2, slots.Count);
        var autosave = Assert.Single(slots, slot => slot.IsAutosave);
        Assert.Equal(FileGameSaveSlotStore.AutosaveSlotName, autosave.Name);
        Assert.Equal(snapshot.ElapsedGameTime, autosave.ElapsedGameTime);
        Assert.Single(slots, slot => !slot.IsAutosave && slot.Name == "manual");
    }

    [Fact]
    public async Task List_WhenSlotIsMalformed_KeepsItVisibleWithoutElapsedTime()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        Directory.CreateDirectory(directory.Path);
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "broken.json"),
            "{ invalid json",
            TestContext.Current.CancellationToken);

        var slots = await store.ListAsync(TestContext.Current.CancellationToken);

        var slot = Assert.Single(slots);
        Assert.Equal("broken", slot.Name);
        Assert.Null(slot.ElapsedGameTime);
    }

    [Fact]
    public async Task Delete_NamedSlot_RemovesOnlySelectedSlot()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var cancellationToken = TestContext.Current.CancellationToken;
        var snapshot = CreateSnapshot();
        await store.SaveAsync("keep", snapshot, cancellationToken);
        await store.SaveAsync("remove", snapshot, cancellationToken);

        await store.DeleteAsync("remove", cancellationToken);

        var slots = await store.ListAsync(cancellationToken);
        Assert.Equal("keep", Assert.Single(slots).Name);
    }

    [Fact]
    public async Task Delete_Autosave_ThrowsAndPreservesSlot()
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);
        var cancellationToken = TestContext.Current.CancellationToken;
        await store.SaveAsync(
            FileGameSaveSlotStore.AutosaveSlotName,
            CreateSnapshot(),
            cancellationToken);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.DeleteAsync("AUTOSAVE", cancellationToken));

        Assert.Single(await store.ListAsync(cancellationToken));
    }

    [Theory]
    [InlineData("../outside")]
    [InlineData("bad/name")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("this save name is much too long to be accepted by the store")]
    public async Task Save_InvalidSlotName_ThrowsArgumentException(string name)
    {
        using var directory = new TemporaryDirectory();
        var store = CreateStore(directory.Path);

        await Assert.ThrowsAsync<ArgumentException>(
            () => store.SaveAsync(name, CreateSnapshot(), TestContext.Current.CancellationToken));
    }

    private static FileGameSaveSlotStore CreateStore(string directoryPath) =>
        new(new GameSaveSerializer(), directoryPath);

    private static GameSaveSnapshot CreateSnapshot()
    {
        var homeId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var remoteId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

        return new GameSaveSnapshot(
            DateTimeOffset.Parse("2026-12-01T10:15:00+01:00"),
            1234.50m,
            TimeSpan.FromMinutes(11),
            TimeSpan.FromMinutes(1),
            1440,
            2,
            ImmutableArray.Create(
                new GameSaveServerSnapshot(homeId, "home", 0m, 0m, 1, 1, 8, true),
                new GameSaveServerSnapshot(remoteId, "remote", 100m, 500m, 2, 3, 16, false)),
            ImmutableArray.Create(new GameSaveConnectionSnapshot(homeId, remoteId)),
            "nullbyte.default",
            "1.0.0")
        {
            ProgressionRunId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd")
        };
    }
}
