using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class TargetedFileGameplayTests
{
    private static GameEngine CreateScannedEngine(GameSetup? setup = null)
    {
        var engine = TestGame.CreateEngine(setup ?? TestSetup.Starter);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    [Fact]
    public void TargetedFileQueries_ListAndRead_AreReadOnlyAndDoNotRecordDiscoveries()
    {
        var engine = CreateScannedEngine();
        TestGame.ExecuteSuccess(
            engine,
            new WriteServerFileCommand(TestSetup.N00dlesId, "etc/system/profile.cfg", "classified"),
            Actor.Script("s1"));
        engine.Commit();

        var files = engine.ExecuteQuery(new GetServerFilesQuery(TestSetup.N00dlesId));
        var content = engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "etc/system/profile.cfg"));
        var publication = engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.NotNull(files);
        Assert.Equal(TestSetup.N00dlesId, files.ServerId);
        Assert.Equal("n00dles", files.Hostname);
        Assert.Equal(
            ["advert/new-cyberdeck.msg", "etc/system/profile.cfg", "hello.cs"],
            files.Files);
        Assert.NotNull(content);
        Assert.Equal(TestSetup.N00dlesId, content.ServerId);
        Assert.Equal("etc/system/profile.cfg", content.Path);
        Assert.Equal("classified", content.Content);
        Assert.Empty(publication.Events);
        Assert.DoesNotContain("archive.worker-pool", snapshot.Chronicle.Discoveries);
    }

    [Fact]
    public void TargetedFileQueries_MissingInvalidOrUndiscoveredTargets_ReturnNull()
    {
        var engine = CreateScannedEngine();

        Assert.Null(engine.ExecuteQuery(new GetServerFilesQuery(TestSetup.FoodNStuffId)));
        Assert.Null(engine.ExecuteQuery(new GetServerFilesQuery(TestSetup.MissingId)));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "missing.txt")));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "advert")));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "bad\\path")));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.FoodNStuffId, "hello.cs")));
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void WriteServerFileCommand_NestedPath_CreatesParentsAndEmitsCreationEvents()
    {
        var engine = CreateScannedEngine();

        var result = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.N00dlesId, "deep/nested/new.txt", "written"),
            Actor.Script("s1"));
        var events = engine.Commit().Events;

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("deep/nested/new.txt", result.Value);
        Assert.Collection(
            events,
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal("n00dles", created.Hostname);
                Assert.Equal("deep", created.Path);
                Assert.True(created.IsDirectory);
            },
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal("deep/nested", created.Path);
                Assert.True(created.IsDirectory);
            },
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal("deep/nested/new.txt", created.Path);
                Assert.False(created.IsDirectory);
            });
        Assert.Equal(
            "written",
            engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "deep/nested/new.txt"))!.Content);

        TestGame.ExecuteSuccess(
            engine,
            new WriteServerFileCommand(TestSetup.N00dlesId, "deep/nested/new.txt", "updated"),
            Actor.Script("s1"));
        var modifiedEvent = Assert.IsType<FileModified>(Assert.Single(engine.Commit().Events));
        Assert.Equal("n00dles", modifiedEvent.Hostname);
        Assert.Equal("deep/nested/new.txt", modifiedEvent.Path);
    }

    [Fact]
    public void WriteServerFileCommand_InvalidTargetsAndContent_AreRejectedWithoutMutation()
    {
        var engine = CreateScannedEngine();
        var original = engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs"))!.Content;

        var directory = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.N00dlesId, "advert", "x"),
            Actor.Script("s1"));
        var directoryThroughFile = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.N00dlesId, "hello.cs/child.txt", "x"),
            Actor.Script("s1"));
        var missingContent = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.N00dlesId, "new.txt", null!),
            Actor.Script("s1"));
        var invalidPath = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.N00dlesId, "bad\\path", "x"),
            Actor.Script("s1"));
        var undiscovered = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.FoodNStuffId, "new.txt", "x"),
            Actor.Script("s1"));
        var unknown = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.MissingId, "new.txt", "x"),
            Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal("path-is-directory", directory.RejectionCode);
        Assert.Equal("file-operation-failed", directoryThroughFile.RejectionCode);
        Assert.Equal("missing-file-content", missingContent.RejectionCode);
        Assert.Equal("invalid-file-path", invalidPath.RejectionCode);
        Assert.Equal("server-not-discovered", undiscovered.RejectionCode);
        Assert.Equal("server-not-found", unknown.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(
            original,
            engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs"))!.Content);
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "new.txt")));
    }

    [Fact]
    public void DeleteServerFileCommand_ExistingFile_RemovesFileAndEmitsDeletedEvent()
    {
        var engine = CreateScannedEngine();

        var result = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.N00dlesId, "hello.cs"),
            Actor.Script("s1"));
        var deleted = Assert.IsType<FileDeleted>(Assert.Single(engine.Commit().Events));

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("hello.cs", result.Value);
        Assert.Equal("n00dles", deleted.Hostname);
        Assert.Equal("hello.cs", deleted.Path);
        Assert.False(deleted.IsDirectory);
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs")));

        var missing = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.N00dlesId, "hello.cs"),
            Actor.Script("s1"));
        var directory = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.N00dlesId, "advert"),
            Actor.Script("s1"));
        var invalidPath = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.N00dlesId, ""),
            Actor.Script("s1"));
        var undiscovered = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.FoodNStuffId, "hello.cs"),
            Actor.Script("s1"));
        engine.Commit();

        Assert.Equal("file-not-found", missing.RejectionCode);
        Assert.Equal("path-is-directory", directory.RejectionCode);
        Assert.Equal("invalid-file-path", invalidPath.RejectionCode);
        Assert.Equal("server-not-discovered", undiscovered.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void MoveServerFileCommand_NewPath_CreatesParentsAndEmitsMoveEvents()
    {
        var engine = CreateScannedEngine();
        var original = engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs"))!.Content;

        var result = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "hello.cs", "moved/deep/hello.cs"),
            Actor.Script("s1"));
        var events = engine.Commit().Events;

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal("moved/deep/hello.cs", result.Value);
        Assert.Collection(
            events,
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal(("n00dles", "moved", true), (created.Hostname, created.Path, created.IsDirectory));
            },
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal(("n00dles", "moved/deep", true), (created.Hostname, created.Path, created.IsDirectory));
            },
            gameEvent =>
            {
                var deleted = Assert.IsType<FileDeleted>(gameEvent);
                Assert.Equal(("n00dles", "hello.cs", false), (deleted.Hostname, deleted.Path, deleted.IsDirectory));
            },
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal(
                    ("n00dles", "moved/deep/hello.cs", false),
                    (created.Hostname, created.Path, created.IsDirectory));
            });
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs")));
        Assert.Equal(
            original,
            engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "moved/deep/hello.cs"))!.Content);
    }

    [Fact]
    public void MoveServerFileCommand_MissingSourceOrExistingDestination_IsRejectedWithoutMutation()
    {
        var engine = CreateScannedEngine();

        var missing = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "missing.txt", "moved/missing.txt"),
            Actor.Script("s1"));
        var existingFile = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "hello.cs", "advert/new-cyberdeck.msg"),
            Actor.Script("s1"));
        var existingDirectory = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "hello.cs", "advert"),
            Actor.Script("s1"));
        var directorySource = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "advert", "moved/advert"),
            Actor.Script("s1"));
        var invalidDestination = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "hello.cs", "bad\\path"),
            Actor.Script("s1"));
        var fileAncestor = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.N00dlesId, "advert/new-cyberdeck.msg", "hello.cs/child.txt"),
            Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal("file-not-found", missing.RejectionCode);
        Assert.Equal("file-exists", existingFile.RejectionCode);
        Assert.Equal("file-exists", existingDirectory.RejectionCode);
        Assert.Equal("path-is-directory", directorySource.RejectionCode);
        Assert.Equal("invalid-file-path", invalidDestination.RejectionCode);
        Assert.Equal("file-operation-failed", fileAncestor.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.NotNull(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.N00dlesId, "hello.cs")));
    }

    [Fact]
    public void CopyServerFilesCommand_CrossServer_PreservesPathsCreatesParentsAndOverwrites()
    {
        var engine = CreateScannedEngine();
        var sourceContent = engine.ExecuteQuery(
            new GetServerFileContentQuery(TestSetup.N00dlesId, "advert/new-cyberdeck.msg"))!.Content;

        var copy = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.KioskId,
                ["advert/new-cyberdeck.msg"]),
            Actor.Script("s1"));
        var copyEvents = engine.Commit().Events;

        Assert.True(copy.IsSuccess, copy.Message);
        Assert.Equal(["advert/new-cyberdeck.msg"], copy.Value);
        Assert.Collection(
            copyEvents,
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal(("kiosk-04", "advert", true), (created.Hostname, created.Path, created.IsDirectory));
            },
            gameEvent =>
            {
                var created = Assert.IsType<FileCreated>(gameEvent);
                Assert.Equal(
                    ("kiosk-04", "advert/new-cyberdeck.msg", false),
                    (created.Hostname, created.Path, created.IsDirectory));
            });
        Assert.Equal(
            sourceContent,
            engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.KioskId, "advert/new-cyberdeck.msg"))!.Content);

        var overwrite = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.KioskId,
                ["advert/new-cyberdeck.msg"]),
            Actor.Script("s1"));
        var overwriteEvent = Assert.IsType<FileModified>(Assert.Single(engine.Commit().Events));

        Assert.True(overwrite.IsSuccess, overwrite.Message);
        Assert.Equal("kiosk-04", overwriteEvent.Hostname);
        Assert.Equal("advert/new-cyberdeck.msg", overwriteEvent.Path);
    }

    [Fact]
    public void CopyServerFilesCommand_InvalidPathsOrTargets_PreValidateWithoutPartialCopy()
    {
        var engine = CreateScannedEngine();

        var partial = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.HomeId,
                ["hello.cs", "missing.txt"]),
            Actor.Script("s1"));
        var directory = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.KioskId,
                ["advert"]),
            Actor.Script("s1"));
        var undiscoveredDestination = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.FoodNStuffId,
                ["hello.cs"]),
            Actor.Script("s1"));
        var unknownSource = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.MissingId,
                TestSetup.HomeId,
                ["hello.cs"]),
            Actor.Script("s1"));
        var emptyPaths = engine.ExecuteCommand(
            new CopyServerFilesCommand(TestSetup.N00dlesId, TestSetup.HomeId, ImmutableArray<string>.Empty),
            Actor.Script("s1"));
        var invalidPath = engine.ExecuteCommand(
            new CopyServerFilesCommand(TestSetup.N00dlesId, TestSetup.HomeId, ["bad\\path"]),
            Actor.Script("s1"));
        TestGame.ExecuteSuccess(
            engine,
            new WriteServerFileCommand(TestSetup.N00dlesId, "readme.txt/child.txt", "child"),
            Actor.Script("s1"));
        engine.Commit();
        var fileAncestor = engine.ExecuteCommand(
            new CopyServerFilesCommand(
                TestSetup.N00dlesId,
                TestSetup.HomeId,
                ["readme.txt/child.txt"]),
            Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal("file-not-found", partial.RejectionCode);
        Assert.Equal("path-is-directory", directory.RejectionCode);
        Assert.Equal("server-not-discovered", undiscoveredDestination.RejectionCode);
        Assert.Equal("server-not-found", unknownSource.RejectionCode);
        Assert.Equal("invalid-file-operation", emptyPaths.RejectionCode);
        Assert.Equal("invalid-file-path", invalidPath.RejectionCode);
        Assert.Equal("file-operation-failed", fileAncestor.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.HomeId, "hello.cs")));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.HomeId, "readme.txt/child.txt")));
    }

    [Fact]
    public void TargetedFileCommands_TutorialWithoutManageUnlock_AreRejectedByCoreGate()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Mode = GameMode.Tutorial });

        var write = engine.ExecuteCommand(
            new WriteServerFileCommand(TestSetup.HomeId, "a.txt", "a"),
            Actor.Script("s1"));
        var delete = engine.ExecuteCommand(
            new DeleteServerFileCommand(TestSetup.HomeId, "readme.txt"),
            Actor.Script("s1"));
        var move = engine.ExecuteCommand(
            new MoveServerFileCommand(TestSetup.HomeId, "readme.txt", "moved.txt"),
            Actor.Script("s1"));
        var copy = engine.ExecuteCommand(
            new CopyServerFilesCommand(TestSetup.HomeId, TestSetup.HomeId, ["readme.txt"]),
            Actor.Script("s1"));
        var publication = engine.Commit();

        Assert.Equal("unlock-required", write.RejectionCode);
        Assert.Equal("unlock-required", delete.RejectionCode);
        Assert.Equal("unlock-required", move.RejectionCode);
        Assert.Equal("unlock-required", copy.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.NotNull(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.HomeId, "readme.txt")));
        Assert.Null(engine.ExecuteQuery(new GetServerFileContentQuery(TestSetup.HomeId, "a.txt")));
    }
}
