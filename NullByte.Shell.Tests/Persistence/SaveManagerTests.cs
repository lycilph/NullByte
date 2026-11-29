using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using NullByte.Shell.Persistence;
using NullByte.Shell.Tests.Infrastructure;

namespace NullByte.Shell.Tests.Persistence;

public sealed class SaveManagerTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Saving

    [Fact]
    public async Task SaveAsync_WritesTheCapturedGameToTheNamedSlot()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var store = Substitute.For<ISaveStore>();

        await ShellTestSetup.CreateSaveManager(store).SaveAsync(session, "slot1", Token);

        await store.Received(1).WriteAsync("slot1", Arg.Is<string>(json => json.Length > 0), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveAsync_StampsTheSaveWithTheTimeProvidersTime()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var store = new InMemorySaveStore();
        var time = new FakeTimeProvider(new DateTimeOffset(2031, 5, 6, 7, 8, 9, TimeSpan.Zero));

        await ShellTestSetup.CreateSaveManager(store, time).SaveAsync(session, "slot1", Token);

        var saved = ShellTestSetup.Serializer.Deserialize((await store.ReadAsync("slot1", Token))!);

        Assert.Equal(new DateTimeOffset(2031, 5, 6, 7, 8, 9, TimeSpan.Zero), saved.SavedAtUtc);
    }

    [Fact]
    public async Task SaveAsync_WhenTheStoreFails_ThrowsAndLaterSavesStillWork()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var store = Substitute.For<ISaveStore>();
        store
            .WriteAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("disk full")), Task.CompletedTask);
        var manager = ShellTestSetup.CreateSaveManager(store);

        var exception = await Assert.ThrowsAsync<IOException>(() => manager.SaveAsync(session, "slot1", Token));
        Assert.Equal("disk full", exception.Message);

        // The failed save must not leave the manager locked.
        await manager.SaveAsync(session, "slot1", Token);

        await store.Received(2).WriteAsync("slot1", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SaveAsync_WithACanceledToken_ThrowsAndWritesNothing()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var store = Substitute.For<ISaveStore>();
        using var canceled = new CancellationTokenSource();
        await canceled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => ShellTestSetup.CreateSaveManager(store).SaveAsync(session, "slot1", canceled.Token));

        await store.DidNotReceiveWithAnyArgs().WriteAsync(default!, default!, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SaveAsync_WithoutASession_Throws()
    {
        var manager = ShellTestSetup.CreateSaveManager(Substitute.For<ISaveStore>());

        await Assert.ThrowsAsync<ArgumentNullException>(() => manager.SaveAsync(null!, "slot1", Token));
    }

    // Loading

    [Fact]
    public async Task SaveAsync_ThenLoadAsync_RoundTripsTheSlot()
    {
        var (session, _, _) = await ShellTestSetup.StartPlayedGameAsync(new RecordingOutput());
        await using var keepAlive = session;
        var manager = ShellTestSetup.CreateSaveManager(new InMemorySaveStore());

        await manager.SaveAsync(session, "slot1", Token);

        var restored = await manager.LoadAsync("slot1", Token);

        Assert.NotNull(restored);
        Assert.Equal(new[] { "loop.cx" }, restored.State.FileSystem.ListFiles("home"));
    }

    [Fact]
    public async Task LoadAsync_WithAMissingSlot_ReturnsNull()
    {
        var manager = ShellTestSetup.CreateSaveManager(new InMemorySaveStore());

        Assert.Null(await manager.LoadAsync("missing", Token));
    }

    [Fact]
    public async Task LoadAsync_WithASaveThatCannotBeRead_Throws()
    {
        var store = new InMemorySaveStore();
        await store.WriteAsync("broken", "this is not a save", Token);

        await Assert.ThrowsAnyAsync<Exception>(() => ShellTestSetup.CreateSaveManager(store).LoadAsync("broken", Token));
    }

    // Deleting and listing

    [Fact]
    public async Task DeleteAsync_RemovesTheSlot()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var manager = ShellTestSetup.CreateSaveManager(new InMemorySaveStore());
        await manager.SaveAsync(session, "slot1", Token);

        await manager.DeleteAsync("slot1", Token);

        Assert.Null(await manager.LoadAsync("slot1", Token));
    }

    [Fact]
    public async Task ListAsync_ReturnsTheSlotsOfTheStore()
    {
        await using var session = await ShellTestSetup.StartSessionAsync(new RecordingOutput());
        var manager = ShellTestSetup.CreateSaveManager(new InMemorySaveStore());
        await manager.SaveAsync(session, "one", Token);
        await manager.SaveAsync(session, "two", Token);

        var slots = await manager.ListAsync(Token);

        Assert.Equal(["one", "two"], slots.Select(slot => slot.Name).Order());
    }

    // Construction

    [Fact]
    public void Constructor_WithNullArguments_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new SaveManager(null!, ShellTestSetup.Serializer));
        Assert.Throws<ArgumentNullException>(() => new SaveManager(Substitute.For<ISaveStore>(), null!));
    }
}
