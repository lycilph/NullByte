using NullByte.Core.Contracts;
using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class FileTransferGameplayTests
{
    [Fact]
    public void MovePathCommand_InvalidDescendantLength_LeavesTreeAndEventsUntouched()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new MakeDirectoryCommand("notes/empty"), Actor.Terminal);
        engine.Commit();
        var destination = new string('x', VirtualPath.MaxLength);

        var result = engine.ExecuteCommand(new MovePathCommand("notes", destination), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Empty(engine.Commit().Events);
        Assert.NotNull(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "notes/empty")));
        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("home", destination)));
    }

    [Fact]
    public void FileTransferCommands_TutorialWithoutUnlock_AreRejected()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Mode = GameMode.Tutorial });

        Assert.Equal("unlock-required", engine.ExecuteCommand(new MovePathCommand("notes", "other"), Actor.Terminal).RejectionCode);
        Assert.Equal("unlock-required", engine.ExecuteCommand(new CopyFileCommand("readme.txt", "other"), Actor.Terminal).RejectionCode);
        Assert.Equal("unlock-required", engine.ExecuteCommand(new RemoveDirectoryCommand("notes"), Actor.Terminal).RejectionCode);
        Assert.Equal("unlock-required", engine.ExecuteCommand(new CopyToServerCommand(["readme.txt"], "home"), Actor.Terminal).RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void MovePathCommand_Directory_MovesContentsAndEmptyDirectories()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new MakeDirectoryCommand("notes/empty"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new MovePathCommand("notes", "archive/notes"), Actor.Terminal);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Null(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "notes")));
        Assert.NotNull(engine.ExecuteQuery(new GetDirectoryListingQuery("home", "archive/notes/empty")));
        Assert.NotNull(engine.ExecuteQuery(new GetFileContentQuery("home", "archive/notes/boot.txt")));
    }

    [Fact]
    public void CopyFileCommand_ExistingDirectory_PreservesNameWithoutOverwriting()
    {
        var engine = TestGame.CreateEngine();
        var copy = engine.ExecuteCommand(new CopyFileCommand("readme.txt", "notes"), Actor.Terminal);
        var repeat = engine.ExecuteCommand(new CopyFileCommand("readme.txt", "notes"), Actor.Terminal);

        Assert.True(copy.IsSuccess, copy.Message);
        Assert.Equal("notes/readme.txt", copy.Value);
        Assert.False(repeat.IsSuccess);
        Assert.Equal(engine.ExecuteQuery(new GetFileContentQuery("home", "readme.txt"))!.Content,
            engine.ExecuteQuery(new GetFileContentQuery("home", "notes/readme.txt"))!.Content);
    }

    [Fact]
    public void MovePathCommand_IntoItselfOrWorkingDirectoryAncestor_IsRejected()
    {
        var engine = TestGame.CreateEngine();
        var recursive = engine.ExecuteCommand(new MovePathCommand("notes", "notes/sub"), Actor.Terminal);
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();
        var current = engine.ExecuteCommand(new MovePathCommand(".", "/elsewhere"), Actor.Terminal);

        Assert.False(recursive.IsSuccess);
        Assert.False(current.IsSuccess);
        Assert.Empty(engine.Commit().Events);
        Assert.NotNull(engine.ExecuteQuery(new GetFileContentQuery("home", "notes/boot.txt")));
    }

    [Fact]
    public void RemoveDirectoryCommand_FileOrNonemptyDirectory_IsRejected()
    {
        var engine = TestGame.CreateEngine();
        Assert.False(engine.ExecuteCommand(new RemoveDirectoryCommand("readme.txt"), Actor.Terminal).IsSuccess);
        Assert.False(engine.ExecuteCommand(new RemoveDirectoryCommand("notes"), Actor.Terminal).IsSuccess);
        Assert.False(engine.ExecuteCommand(new RemoveDirectoryCommand("/"), Actor.Terminal).IsSuccess);
        Assert.Empty(engine.Commit().Events);
        engine.ExecuteCommand(new MakeDirectoryCommand("empty"), Actor.Terminal);
        engine.Commit();
        Assert.True(engine.ExecuteCommand(new RemoveDirectoryCommand("empty"), Actor.Terminal).IsSuccess);
        Assert.True(Assert.IsType<FileDeleted>(Assert.Single(engine.Commit().Events)).IsDirectory);
    }

    [Fact]
    public void CopyToServerCommand_RelativePaths_CopiesAtomicallyToDiscoveredHost()
    {
        var engine = TestGame.CreateEngine();
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.ExecuteCommand(new ChangeDirectoryCommand("notes"), Actor.Terminal);
        engine.Commit();

        var invalid = engine.ExecuteCommand(new CopyToServerCommand(["boot.txt", "missing"], "n00dles"), Actor.Terminal);
        Assert.False(invalid.IsSuccess);
        Assert.Empty(engine.Commit().Events);
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("n00dles", "notes/boot.txt")));
        var valid = engine.ExecuteCommand(new CopyToServerCommand(["boot.txt", "/readme.txt"], "n00dles"), Actor.Terminal);
        Assert.True(valid.IsSuccess, valid.Message);
        Assert.NotNull(engine.ExecuteQuery(new GetFileContentQuery("n00dles", "notes/boot.txt")));
        Assert.NotNull(engine.ExecuteQuery(new GetFileContentQuery("n00dles", "readme.txt")));
    }
}
