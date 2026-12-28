using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;

namespace NullByte.Core.Tests;

public sealed class FileGameplayTests
{
    [Fact]
    public void StarterHome_HasSeededReadmeNotesAndScript()
    {
        var engine = TestGame.CreateEngine();

        var root = engine.ExecuteQuery(new GetDirectoryListingQuery("home", ""));
        var notes = engine.ExecuteQuery(new GetDirectoryListingQuery("home", "notes"));
        var scripts = engine.ExecuteQuery(new GetDirectoryListingQuery("home", "scripts"));
        var readme = engine.ExecuteQuery(new GetFileContentQuery("home", "readme.txt"));
        var boot = engine.ExecuteQuery(new GetFileContentQuery("home", "notes/boot.txt"));
        var script = engine.ExecuteQuery(new GetFileContentQuery("home", "scripts/hello.cs"));

        Assert.NotNull(root);
        Assert.Equal(
            [new DirectoryEntryQueryResult("notes", true), new DirectoryEntryQueryResult("scripts", true), new DirectoryEntryQueryResult("readme.txt", false)],
            root.Entries);
        Assert.NotNull(notes);
        Assert.Equal([new DirectoryEntryQueryResult("boot.txt", false)], notes.Entries);
        Assert.NotNull(scripts);
        Assert.Equal([new DirectoryEntryQueryResult("hello.cs", false)], scripts.Entries);
        Assert.NotNull(readme);
        Assert.Contains("NullByte starter node", readme.Content);
        Assert.NotNull(boot);
        Assert.Contains("NB-0001 initialized", boot.Content);
        Assert.NotNull(script);
        Assert.Contains("nb.Player", script.Content);
        Assert.Contains("nb.Server.HackAsync", script.Content);
        Assert.DoesNotContain("nb.HackAsync(", script.Content);
    }

    [Fact]
    public void StarterN00dles_HasSeededHardwareAdvertFile()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var advert = engine.ExecuteQuery(new GetFileContentQuery(
            GameContent.HardwareAdvertHostname,
            GameContent.HardwareAdvertPath));

        Assert.NotNull(advert);
        Assert.Equal(GameContent.HardwareAdvertPath, advert.Path);
        Assert.Contains("Kestrel-IX", advert.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadFileCommand_ValidFile_ReturnsContentAndEmitsFileRead()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new ReadFileCommand("boot.txt"), Actor.Terminal);
        var fileRead = Assert.IsType<FileRead>(Assert.Single(engine.Commit().Events));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("home", result.Value!.Hostname);
        Assert.Equal("notes/boot.txt", result.Value.Path);
        Assert.Contains("NB-0001 initialized", result.Value.Content, StringComparison.Ordinal);
        Assert.Equal("home", fileRead.Hostname);
        Assert.Equal("notes/boot.txt", fileRead.Path);
    }

    [Fact]
    public void ReadFileCommand_MissingOrInvalidPath_IsRejectedWithoutEvents()
    {
        var engine = TestGame.CreateEngine();

        var missing = engine.ExecuteCommand(new ReadFileCommand("missing.txt"), Actor.Terminal);
        var invalid = engine.ExecuteCommand(new ReadFileCommand(""), Actor.Terminal);

        Assert.False(missing.IsSuccess);
        Assert.Equal("path-not-found", missing.RejectionCode);
        Assert.False(invalid.IsSuccess);
        Assert.Equal("invalid-path", invalid.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void ChangeDirectoryCommand_RelativeAndParentPaths_ResolveAndEmitEvent()
    {
        var engine = TestGame.CreateEngine();

        var enter = engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(enter.IsSuccess);
        Assert.Equal("notes", enter.Value);
        Assert.Equal("notes", publication.View.Player.CurrentDirectory);
        var changed = Assert.IsType<WorkingDirectoryChanged>(Assert.Single(publication.Events));
        Assert.Equal("notes", changed.Directory);

        var parent = engine.ExecuteCommand(new ChangeDirectoryCommand(".."), Actor.Terminal);
        Assert.True(parent.IsSuccess);
        Assert.Equal(string.Empty, parent.Value);
    }

    [Fact]
    public void ChangeDirectoryCommand_InvalidOrMissingDirectory_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var missing = engine.ExecuteCommand(new ChangeDirectoryCommand("missing"), Actor.Terminal);
        var invalid = engine.ExecuteCommand(new ChangeDirectoryCommand("bad\\path"), Actor.Terminal);

        Assert.False(missing.IsSuccess);
        Assert.Equal("directory-not-found", missing.RejectionCode);
        Assert.False(invalid.IsSuccess);
        Assert.Equal("invalid-path", invalid.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void WriteFileCommand_CreatesAndModifiesRelativeToCurrentDirectory()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var created = engine.ExecuteCommand(new WriteFileCommand("todo.txt", "buy ram"), Actor.Terminal);
        var createdEvents = engine.Commit().Events;

        Assert.True(created.IsSuccess);
        Assert.Equal("notes/todo.txt", created.Value);
        var createdEvent = Assert.IsType<FileCreated>(Assert.Single(createdEvents));
        Assert.Equal("notes/todo.txt", createdEvent.Path);
        Assert.False(createdEvent.IsDirectory);
        Assert.Equal("buy ram", engine.ExecuteQuery(new GetFileContentQuery("home", "notes/todo.txt"))!.Content);

        var modified = engine.ExecuteCommand(new WriteFileCommand("todo.txt", "buy more ram"), Actor.Terminal);
        var modifiedEvents = engine.Commit().Events;

        Assert.True(modified.IsSuccess);
        var modifiedEvent = Assert.IsType<FileModified>(Assert.Single(modifiedEvents));
        Assert.Equal("notes/todo.txt", modifiedEvent.Path);
        Assert.Equal("buy more ram", engine.ExecuteQuery(new GetFileContentQuery("home", "notes/todo.txt"))!.Content);
    }

    [Fact]
    public void WriteFileCommand_MissingParentOrDirectoryTarget_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var missingParent = engine.ExecuteCommand(new WriteFileCommand("missing/file.txt", "x"), Actor.Terminal);
        var directoryTarget = engine.ExecuteCommand(new WriteFileCommand("notes", "x"), Actor.Terminal);
        var emptyPath = engine.ExecuteCommand(new WriteFileCommand("", "x"), Actor.Terminal);

        Assert.False(missingParent.IsSuccess);
        Assert.Equal("directory-not-found", missingParent.RejectionCode);
        Assert.False(directoryTarget.IsSuccess);
        Assert.Equal("path-is-directory", directoryTarget.RejectionCode);
        Assert.False(emptyPath.IsSuccess);
        Assert.Equal("invalid-path", emptyPath.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void MakeDirectoryCommand_ValidPath_CreatesDirectoryAndEmitsEvent()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new MakeDirectoryCommand("inbox"), Actor.Terminal);
        var events = engine.Commit().Events;

        Assert.True(result.IsSuccess);
        Assert.Equal("inbox", result.Value);
        var created = Assert.IsType<FileCreated>(Assert.Single(events));
        Assert.True(created.IsDirectory);
        Assert.Equal("inbox", created.Path);
        var listing = engine.ExecuteQuery(new GetDirectoryListingQuery("home", ""));
        Assert.NotNull(listing);
        Assert.Contains(listing.Entries, entry => entry.Name == "inbox" && entry.IsDirectory);
    }

    [Fact]
    public void MakeDirectoryCommand_ExistingOrMissingParent_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var existing = engine.ExecuteCommand(new MakeDirectoryCommand("notes"), Actor.Terminal);
        var root = engine.ExecuteCommand(new MakeDirectoryCommand("/"), Actor.Terminal);
        var missingParent = engine.ExecuteCommand(new MakeDirectoryCommand("missing/child"), Actor.Terminal);

        Assert.False(existing.IsSuccess);
        Assert.Equal("path-already-exists", existing.RejectionCode);
        Assert.False(root.IsSuccess);
        Assert.Equal("path-already-exists", root.RejectionCode);
        Assert.False(missingParent.IsSuccess);
        Assert.Equal("directory-not-found", missingParent.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void DeletePathCommand_FileAndDirectoryRules_AreEnforced()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new WriteFileCommand("temp.txt", "temporary"), Actor.Terminal);
        engine.Commit();

        var file = engine.ExecuteCommand(new DeletePathCommand("temp.txt"), Actor.Terminal);
        var fileEvents = engine.Commit().Events;

        Assert.True(file.IsSuccess);
        var deletedFile = Assert.IsType<FileDeleted>(Assert.Single(fileEvents));
        Assert.False(deletedFile.IsDirectory);
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("home", "temp.txt")));

        var missing = engine.ExecuteCommand(new DeletePathCommand("temp.txt"), Actor.Terminal);
        var root = engine.ExecuteCommand(new DeletePathCommand("/"), Actor.Terminal);
        var notEmpty = engine.ExecuteCommand(new DeletePathCommand("notes"), Actor.Terminal);

        Assert.False(missing.IsSuccess);
        Assert.Equal("path-not-found", missing.RejectionCode);
        Assert.False(root.IsSuccess);
        Assert.Equal("cannot-delete-root", root.RejectionCode);
        Assert.False(notEmpty.IsSuccess);
        Assert.Equal("directory-not-empty", notEmpty.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var recursive = engine.ExecuteCommand(new DeletePathCommand("notes", Recursive: true), Actor.Terminal);
        var recursiveEvents = engine.Commit().Events;

        Assert.True(recursive.IsSuccess);
        var deletedDirectory = Assert.IsType<FileDeleted>(Assert.Single(recursiveEvents));
        Assert.True(deletedDirectory.IsDirectory);
        Assert.Equal("notes", deletedDirectory.Path);
        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "notes")));
    }

    [Fact]
    public void DeletePathCommand_CurrentWorkingDirectory_IsRejected()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var current = engine.ExecuteCommand(new DeletePathCommand(".", Recursive: true), Actor.Terminal);
        var root = engine.ExecuteCommand(new DeletePathCommand("..", Recursive: true), Actor.Terminal);

        Assert.False(current.IsSuccess);
        Assert.Equal("cannot-delete-current-directory", current.RejectionCode);
        Assert.False(root.IsSuccess);
        Assert.Equal("cannot-delete-root", root.RejectionCode);
    }

    [Fact]
    public void FileQueries_UndiscoveredHostOrInvalidPath_ReturnNull()
    {
        var engine = TestGame.CreateEngine();

        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("n00dles", "")));
        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "missing")));
        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "bad\\path")));
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("n00dles", "readme.txt")));
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("home", "missing.txt")));
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("home", "")));
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("home", "bad\\path")));
    }
}
