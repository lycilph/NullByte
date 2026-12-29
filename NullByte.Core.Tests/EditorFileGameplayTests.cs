using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class EditorFileGameplayTests
{
    [Fact]
    public void FileQueries_WriteTwice_AdvanceRevisionAndModificationTime()
    {
        var engine = TestGame.CreateEngine();

        var created = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "notes/edit.txt", "one"),
            Actor.Ui);
        var second = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "notes/edit.txt", "two"),
            Actor.Ui);
        var query = engine.ExecuteQuery(new GetFileContentQuery("home", "notes/edit.txt"));

        Assert.True(created.Revision.IsValid);
        Assert.True(second.Revision.Value > created.Revision.Value);
        Assert.True(second.ModifiedAt >= created.ModifiedAt);
        Assert.NotNull(query);
        Assert.Equal(second.Revision, query.Revision);
        Assert.Equal(second.ModifiedAt, query.ModifiedAt);
        Assert.Equal("two", query.Content);
    }

    [Fact]
    public void SaveServerFileCommand_StaleOrMissingRevision_IsRejectedWithoutMutation()
    {
        var engine = TestGame.CreateEngine();
        var first = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "race.txt", "one"),
            Actor.Ui);
        engine.Commit();
        TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "race.txt", "external"),
            Actor.Ui);
        engine.Commit();

        var stale = engine.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.HomeId, "race.txt", "mine", first.Revision),
            Actor.Ui);
        var deleted = engine.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.HomeId, "missing.txt", "mine", first.Revision),
            Actor.Ui);

        Assert.Equal("file-changed", stale.RejectionCode);
        Assert.Equal("file-deleted", deleted.RejectionCode);
        Assert.Empty(engine.Commit().Events);
        Assert.Equal("external", engine.ExecuteQuery(new GetFileContentQuery("home", "race.txt"))!.Content);
    }

    [Fact]
    public void SaveServerFileCommand_CurrentRevision_ReplacesFileAndEmitsModification()
    {
        var engine = TestGame.CreateEngine();
        var first = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "race.txt", "one"),
            Actor.Ui);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.HomeId, "race.txt", "mine", first.Revision),
            Actor.Ui);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(result.Value!.Revision.Value > first.Revision.Value);
        var modified = Assert.IsType<FileModified>(Assert.Single(publication.Events));
        Assert.Equal("race.txt", modified.Path);
        Assert.Equal("mine", engine.ExecuteQuery(new GetFileContentQuery("home", "race.txt"))!.Content);
    }

    [Fact]
    public void SaveServerFileCommand_UndiscoveredTargetOrDisabledParents_IsRejected()
    {
        var engine = TestGame.CreateEngine();

        var undiscovered = engine.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.N00dlesId, "edit.txt", "x"),
            Actor.Ui);
        var missingParent = engine.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.HomeId, "missing/edit.txt", "x", CreateParents: false),
            Actor.Ui);

        Assert.Equal("server-not-discovered", undiscovered.RejectionCode);
        Assert.Equal("directory-not-found", missingParent.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void FileMetadata_UsesInjectedTimeProvider()
    {
        var time = new FakeTimeProvider();
        var engine = new GameEngine(TestGame.Options, TestSetup.Starter, time);
        var first = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "clock.txt", "one"),
            Actor.Ui);
        time.Advance(TimeSpan.FromMinutes(5));
        var second = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "clock.txt", "two"),
            Actor.Ui);

        Assert.Equal(DateTimeOffset.UnixEpoch, first.ModifiedAt);
        Assert.Equal(DateTimeOffset.UnixEpoch.AddMinutes(5), second.ModifiedAt);
    }

    [Fact]
    public void RestoredFile_FreshRevision_DoesNotValidatePreRestoreToken()
    {
        var engine = TestGame.CreateEngine();
        var before = TestGame.ExecuteSuccess(
            engine,
            new SaveServerFileCommand(TestSetup.HomeId, "persist.txt", "saved"),
            Actor.Ui);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var restored = TestGame.CreateRestoredEngine(snapshot);
        var query = restored.ExecuteQuery(new GetFileContentQuery("home", "persist.txt"));

        Assert.NotNull(query);
        Assert.NotEqual(before.Revision, query.Revision);
        var rejected = restored.ExecuteCommand(
            new SaveServerFileCommand(TestSetup.HomeId, "persist.txt", "stale", before.Revision),
            Actor.Ui);
        Assert.Equal("file-changed", rejected.RejectionCode);
    }
}
