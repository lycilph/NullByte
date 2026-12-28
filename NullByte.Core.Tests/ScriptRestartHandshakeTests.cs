using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class ScriptRestartHandshakeTests
{
    private static GameEngine CreateEngine()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        return engine;
    }

    private static PersistedScriptProcess Record(
        string filename = "scripts/hello.cs",
        ImmutableArray<string> args = default,
        int threads = 1,
        Guid storageId = default,
        ImmutableDictionary<string, PersistedScriptValue>? storage = null) =>
        new(TestSetup.HomeId, filename, args.IsDefault ? [] : args, threads)
        {
            StorageId = storageId,
            Storage = storage ?? ImmutableDictionary<string, PersistedScriptValue>.Empty
        };

    [Fact]
    public void PendingScriptRestartHandshake_QueueQueryAndClaim_MovesRecordsOnceWithoutEvents()
    {
        var engine = CreateEngine();
        var firstId = Guid.NewGuid();
        var secondId = Guid.NewGuid();
        var first = Record(
            "scripts/hello.cs",
            ["first"],
            2,
            firstId,
            ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("count", new PersistedScriptValue.Int32Value(41)));
        var second = Record("readme.txt", ["second"], 1, secondId);

        var queued = TestGame.ExecuteSuccess(
            engine,
            new QueuePendingScriptRestartsCommand([first, second]),
            Actor.System);
        var queuePublication = engine.Commit();
        var pending = engine.ExecuteQuery(new GetPendingScriptRestartsQuery());

        Assert.Equal(2, queued);
        Assert.Empty(queuePublication.Events);
        Assert.Equal([firstId, secondId], pending.Select(record => record.StorageId));
        Assert.Equal(["scripts/hello.cs", "readme.txt"], pending.Select(record => record.Filename));
        Assert.Equal(["first"], pending[0].Args);
        Assert.Equal(2, pending[0].Threads);
        Assert.Equal(
            new PersistedScriptValue.Int32Value(41),
            pending[0].Storage["count"]);

        var claimed = TestGame.ExecuteSuccess(
            engine,
            new ClaimPendingScriptRestartsCommand(),
            Actor.System);
        var claimPublication = engine.Commit();

        Assert.Equal([firstId, secondId], claimed.Select(record => record.StorageId));
        Assert.Empty(claimPublication.Events);
        Assert.Empty(engine.ExecuteQuery(new GetPendingScriptRestartsQuery()));
        Assert.Empty(TestGame.ExecuteSuccess(engine, new ClaimPendingScriptRestartsCommand(), Actor.System));
    }

    [Fact]
    public void QueuePendingScriptRestartsCommand_InvalidRecords_RejectedAtomically()
    {
        var engine = CreateEngine();
        var existingId = Guid.NewGuid();
        TestGame.ExecuteSuccess(
            engine,
            new QueuePendingScriptRestartsCommand([Record(storageId: existingId)]),
            Actor.System);
        engine.Commit();

        var deep = new PersistedScriptValue.RealValue(double.NaN);
        var invalidRecords = new PersistedScriptProcess?[]
        {
            null,
            new PersistedScriptProcess(TestSetup.MissingId, "scripts/hello.cs", [], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "../scripts/hello.cs", [], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "/scripts/hello.cs", [], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/hello.cs", default, 1),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/hello.cs", [null!], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/hello.cs", [], 0),
            Record(storageId: Guid.NewGuid(), storage: ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("", new PersistedScriptValue.Int32Value(1))),
            Record(storageId: Guid.NewGuid(), storage: ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("bad", deep)),
            Record(storageId: existingId)
        };

        foreach (var invalid in invalidRecords)
        {
            ImmutableArray<PersistedScriptProcess> records = invalid is null
                ? [null!]
                : [invalid];
            var result = engine.ExecuteCommand(
                new QueuePendingScriptRestartsCommand(records),
                Actor.System);

            Assert.False(result.IsSuccess);
            Assert.Equal("invalid-script-restart", result.RejectionCode);
            Assert.Empty(engine.Commit().Events);
            Assert.Single(engine.ExecuteQuery(new GetPendingScriptRestartsQuery()));
        }

        var duplicateId = Guid.NewGuid();
        var duplicateResult = engine.ExecuteCommand(
            new QueuePendingScriptRestartsCommand(
                [Record(storageId: duplicateId), Record(storageId: duplicateId)]),
            Actor.System);
        Assert.False(duplicateResult.IsSuccess);
        Assert.Equal("invalid-script-restart", duplicateResult.RejectionCode);
        Assert.Single(engine.ExecuteQuery(new GetPendingScriptRestartsQuery()));
    }

    [Fact]
    public void StartScriptProcessCommand_RestoredStorage_IsAvailableToTheNewProcess()
    {
        var engine = CreateEngine();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("count", new PersistedScriptValue.Int32Value(41));

        var pid = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                RamCost: 1.6,
                StorageId: Guid.NewGuid(),
                Storage: storage),
            Actor.System);
        engine.Commit();

        var restored = engine.ExecuteQuery(
            new GetScriptStorageQuery(pid, ScriptActors.ForProcess(pid)));
        Assert.NotNull(restored);
        Assert.Equal(storage["target"], restored["target"]);
        Assert.Equal(storage["count"], restored["count"]);
    }

    [Fact]
    public void ScriptState_CapturePersistableProcesses_ExcludesChildrenOfRunningProcessesAndKeepsStorage()
    {
        var state = new ScriptState();
        var sharedStorage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("value", new PersistedScriptValue.TextValue("stored"));
        var parentStorageId = Guid.NewGuid();
        var parent = state.AddProcess(
            TestSetup.HomeId,
            "scripts/parent.cs",
            ["parent"],
            2,
            2d,
            [],
            parentStorageId,
            sharedStorage);
        state.AddProcess(
            TestSetup.HomeId,
            "scripts/child.cs",
            ["child"],
            1,
            1d,
            [parent.Pid],
            Guid.NewGuid(),
            ImmutableDictionary<string, PersistedScriptValue>.Empty);
        state.AddProcess(
            TestSetup.HomeId,
            "scripts/other.cs",
            [],
            1,
            1d,
            [],
            Guid.NewGuid(),
            ImmutableDictionary<string, PersistedScriptValue>.Empty);

        var running = state.CapturePersistableProcesses();

        Assert.Equal(["scripts/parent.cs", "scripts/other.cs"], running.Select(record => record.Filename));
        var parentRecord = running[0];
        Assert.Equal(parentStorageId, parentRecord.StorageId);
        Assert.Equal(TestSetup.HomeId, parentRecord.HostServerId);
        Assert.Equal(["parent"], parentRecord.Args);
        Assert.Equal(2, parentRecord.Threads);
        Assert.Equal(new PersistedScriptValue.TextValue("stored"), parentRecord.Storage["value"]);

        state.RemoveProcess(parent.Pid);
        var afterParentFinished = state.CapturePersistableProcesses();

        Assert.Equal(2, afterParentFinished.Length);
        Assert.Equal(["scripts/child.cs", "scripts/other.cs"], afterParentFinished.Select(record => record.Filename));
        Assert.Empty(afterParentFinished[0].Storage);
        Assert.Equal(2d, state.GetUsedRam(TestSetup.HomeId));
    }
}
