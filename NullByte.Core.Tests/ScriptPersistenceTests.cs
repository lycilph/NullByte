using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class ScriptPersistenceTests
{
    [Fact]
    public void GetSaveSnapshotQuery_RunningProcesses_CapturesPersistableProcessesAndStorage()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var storageId = Guid.NewGuid();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("count", new PersistedScriptValue.Int32Value(41))
            .Add("items", new PersistedScriptValue.ListValue(
            [
                PersistedScriptValue.Null,
                new PersistedScriptValue.BoolValue(true)
            ]));
        var parent = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                ["parent"],
                2,
                4d,
                StorageId: storageId,
                Storage: storage),
            Actor.System);
        TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                ["child"],
                1,
                1d,
                AncestorPids: [parent]),
            Actor.System);
        var other = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["other"], 1, 1d),
            Actor.System);
        var completed = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["done"], 1, 1d),
            Actor.System);
        TestGame.ExecuteSuccess(
            engine,
            new CompleteScriptProcessCommand(completed, ScriptProcessState.Failed),
            Actor.System);
        var killed = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["killed"], 1, 1d),
            Actor.System);
        TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(killed), Actor.System);
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Equal(15, snapshot.Version);
        Assert.Equal(2, snapshot.Scripts.Length);
        var parentRecord = snapshot.Scripts[0];
        Assert.Equal(TestSetup.HomeId, parentRecord.HostServerId);
        Assert.Equal("scripts/hello.cs", parentRecord.Filename);
        Assert.Equal(["parent"], parentRecord.Args);
        Assert.Equal(2, parentRecord.Threads);
        Assert.Equal(storageId, parentRecord.StorageId);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), parentRecord.Storage["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(41), parentRecord.Storage["count"]);
        var items = Assert.IsType<PersistedScriptValue.ListValue>(parentRecord.Storage["items"]);
        Assert.Equal(PersistedScriptValue.Null, items.Items[0]);
        Assert.Equal(new PersistedScriptValue.BoolValue(true), items.Items[1]);
        var otherRecord = snapshot.Scripts[1];
        Assert.Equal(["other"], otherRecord.Args);
        Assert.Equal(other, engine.ExecuteQuery(new GetScriptProcessQuery(other))!.Pid);
    }

    [Fact]
    public void GameEngine_FromSnapshot_RestoresScriptsAsPendingRestartsWithoutEvents()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var storageId = Guid.NewGuid();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("ratio", new PersistedScriptValue.RealValue(2.5d));
        TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                ["one", "two"],
                3,
                4.8d,
                StorageId: storageId,
                Storage: storage),
            Actor.System);
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        var restored = TestGame.CreateRestoredEngine(snapshot);
        var publication = restored.Commit();
        var pending = restored.ExecuteQuery(new GetPendingScriptRestartsQuery());

        Assert.Empty(publication.Events);
        Assert.Empty(restored.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Equal(0d, restored.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        var record = Assert.Single(pending);
        Assert.Equal(TestSetup.HomeId, record.HostServerId);
        Assert.Equal("scripts/hello.cs", record.Filename);
        Assert.Equal(["one", "two"], record.Args);
        Assert.Equal(3, record.Threads);
        Assert.Equal(storageId, record.StorageId);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), record.Storage["target"]);
        Assert.Equal(new PersistedScriptValue.RealValue(2.5d), record.Storage["ratio"]);
    }

    [Fact]
    public void GameEngine_FromSnapshot_WithVersionFourteen_ThrowsNotSupportedException()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        var exception = Assert.Throws<NotSupportedException>(
            () => TestGame.CreateRestoredEngine(snapshot with { Version = 14 }));

        Assert.Contains("14", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GameEngine_FromSnapshot_InvalidScriptSections_AreRejected()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var validStorageId = Guid.NewGuid();
        TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                ["ok"],
                1,
                1.6d,
                StorageId: validStorageId,
                Storage: ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("value", new PersistedScriptValue.Int32Value(1))),
            Actor.System);
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var valid = Assert.Single(snapshot.Scripts);

        PersistedScriptValue deep = new PersistedScriptValue.TextValue("leaf");
        for (var depth = 0; depth <= ScriptStorageCodec.MaxDepth; depth++)
            deep = new PersistedScriptValue.ListValue([deep]);

        ImmutableArray<PersistedScriptProcess>[] invalidSections =
        [
            default,
            [null!],
            [valid with { HostServerId = TestSetup.MissingId }],
            [valid with { Filename = "../scripts/hello.cs" }],
            [valid with { Filename = "/scripts/hello.cs" }],
            [new PersistedScriptProcess(TestSetup.HomeId, "scripts/hello.cs", default, 1)],
            [valid with { Args = ["ok", null!] }],
            [valid with { Threads = 0 }],
            [valid, valid],
            [valid with
            {
                StorageId = Guid.NewGuid(),
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("", new PersistedScriptValue.Int32Value(1))
            }],
            [valid with
            {
                StorageId = Guid.NewGuid(),
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("bad", new PersistedScriptValue.RealValue(double.NaN))
            }],
            [valid with
            {
                StorageId = Guid.NewGuid(),
                Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("deep", deep)
            }]
        ];

        foreach (var scripts in invalidSections)
        {
            Assert.Throws<ArgumentException>(
                () => TestGame.CreateRestoredEngine(snapshot with { Scripts = scripts }));
        }
    }
}
