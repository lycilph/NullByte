using NullByte.Shell.Persistence;
using NullByte.Shell.Tests.Infrastructure;

namespace NullByte.Shell.Tests.Persistence;

public sealed class FileSaveStoreTests : IDisposable
{
    private readonly TemporaryDirectory directory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose() => directory.Dispose();

    // Writing and reading

    [Fact]
    public async Task WriteAsync_ThenReadAsync_ReturnsWhatWasWritten()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("one", """{"name": "blåbær"}""", Token);

        Assert.Equal("""{"name": "blåbær"}""", await sut.ReadAsync("one", Token));
    }

    [Fact]
    public async Task ReadAsync_WithAMissingSlot_ReturnsNull()
    {
        var sut = new FileSaveStore(directory.Path);

        Assert.Null(await sut.ReadAsync("one", Token));
    }

    [Fact]
    public async Task WriteAsync_CreatesTheDirectoryWhenItDoesNotExist()
    {
        var sut = new FileSaveStore(directory.GetPath("not-yet"));

        await sut.WriteAsync("one", "{}", Token);

        Assert.True(File.Exists(directory.GetPath(Path.Combine("not-yet", "one.json"))));
    }

    [Fact]
    public async Task WriteAsync_WritesUtf8WithoutAByteOrderMark()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("one", "{}", Token);

        var bytes = await File.ReadAllBytesAsync(directory.GetPath("one.json"), Token);

        Assert.Equal("{}"u8.ToArray(), bytes);
    }

    [Fact]
    public async Task WriteAsync_KeepsThePreviousSaveAsABackup()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("one", "first", Token);
        await sut.WriteAsync("one", "second", Token);

        Assert.Equal("second", await sut.ReadAsync("one", Token));
        Assert.Equal("first", await File.ReadAllTextAsync(directory.GetPath("one.json.bak"), Token));
        Assert.Empty(Directory.GetFiles(directory.Path, "*.tmp"));
    }

    // Listing

    [Fact]
    public async Task ListAsync_WithoutADirectory_IsEmpty()
    {
        var sut = new FileSaveStore(directory.GetPath("not-yet"));

        Assert.Empty(await sut.ListAsync(Token));
    }

    [Fact]
    public async Task ListAsync_ReturnsTheNewestSaveFirst_AndIgnoresFilesThatAreNotSaves()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("older", "{}", Token);
        await sut.WriteAsync("newer", "{}", Token);
        await sut.WriteAsync("newer", "{}", Token);   // leaves a newer.json.bak behind

        File.SetLastWriteTimeUtc(directory.GetPath("older.json"), new DateTime(2030, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        File.SetLastWriteTimeUtc(directory.GetPath("newer.json"), new DateTime(2031, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        File.WriteAllText(directory.GetPath("not valid!.json"), "{}");
        File.WriteAllText(directory.GetPath("notes.txt"), "hello");

        var slots = await sut.ListAsync(Token);

        Assert.Equal(["newer", "older"], slots.Select(slot => slot.Name));
        Assert.Equal(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero), slots[0].SavedAtUtc);
    }

    // Deleting

    [Fact]
    public async Task DeleteAsync_RemovesTheSaveAndItsBackup()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("autosave", """{"version": 1}""", Token);
        await sut.WriteAsync("autosave", """{"version": 2}""", Token);

        Assert.True(File.Exists(directory.GetPath("autosave.json")));
        Assert.True(File.Exists(directory.GetPath("autosave.json.bak")));

        await sut.DeleteAsync("autosave", Token);

        Assert.False(File.Exists(directory.GetPath("autosave.json")));
        Assert.False(File.Exists(directory.GetPath("autosave.json.bak")));
    }

    [Fact]
    public async Task DeleteAsync_LeavesOtherSlotsAlone()
    {
        var sut = new FileSaveStore(directory.Path);

        await sut.WriteAsync("autosave", "{}", Token);
        await sut.WriteAsync("before_reset", "{}", Token);

        await sut.DeleteAsync("autosave", Token);

        Assert.False(File.Exists(directory.GetPath("autosave.json")));
        Assert.True(File.Exists(directory.GetPath("before_reset.json")));
    }

    [Fact]
    public async Task DeleteAsync_WhenTheSaveDoesNotExist_DoesNotThrow()
    {
        var sut = new FileSaveStore(directory.Path);

        var exception = await Record.ExceptionAsync(() => sut.DeleteAsync("autosave", Token));

        Assert.Null(exception);
    }

    // Slot names

    [Theory]
    [InlineData("../outside")]
    [InlineData("")]
    [InlineData("a/b")]
    [InlineData("has space")]
    [InlineData("123456789012345678901234567890123")]   // longer than 32 characters
    public async Task UnsafeSlotNames_AreRejectedByEveryOperation(string slot)
    {
        var sut = new FileSaveStore(directory.Path);

        await Assert.ThrowsAsync<ArgumentException>(() => sut.WriteAsync(slot, "x", Token));
        await Assert.ThrowsAsync<ArgumentException>(() => sut.ReadAsync(slot, Token));
        await Assert.ThrowsAsync<ArgumentException>(() => sut.DeleteAsync(slot, Token));
    }
}
