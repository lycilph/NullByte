using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Terminal;
using NullByte.Presentation.Tests.Infrastructure;
using NullByte.Scripting;
using System.Collections.Concurrent;
using System.Collections.Immutable;
using System.IO;
using System.Reactive.Concurrency;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NullByte.Presentation.Tests.Persistence;

public sealed class ScriptPersistenceTests
{
    private static readonly GameLoopOptions LoopOptions = new()
    {
        FixedStep = TimeSpan.FromMilliseconds(50),
        MaxStepsPerIteration = 32,
        MaxBatchSize = 32
    };

    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SaveGameService_PersistedScriptStorage_RoundTripsAllTaggedValueKinds()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        var storageId = Guid.NewGuid();
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("nothing", PersistedScriptValue.Null)
            .Add("flag", new PersistedScriptValue.BoolValue(true))
            .Add("count", new PersistedScriptValue.Int32Value(41))
            .Add("big", new PersistedScriptValue.Int64Value(5_000_000_000L))
            .Add("whole", new PersistedScriptValue.RealValue(2.0d))
            .Add("ratio", new PersistedScriptValue.RealValue(1.5d))
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("items", new PersistedScriptValue.ListValue(
            [
                new PersistedScriptValue.TextValue("a"),
                new PersistedScriptValue.Int32Value(2),
                PersistedScriptValue.Null
            ]))
            .Add("nested", new PersistedScriptValue.MapValue(
                ImmutableDictionary<string, PersistedScriptValue>.Empty
                    .Add("$storageValue", new PersistedScriptValue.BoolValue(true))
                    .Add("kind", new PersistedScriptValue.TextValue("map"))));
        var started = await runtime.SendAsync(
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                ["one", "two"],
                3,
                4.8d,
                StorageId: storageId,
                Storage: storage),
            Actor.System,
            TestCancellation);
        Assert.True(started.IsSuccess, started.Message);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));

        await service.SaveAsync(runtime, "storage", TestCancellation);

        var json = await File.ReadAllTextAsync(Path.Combine(directory.Path, "storage.json"), TestCancellation);
        Assert.Contains("\"version\": 15", json, StringComparison.Ordinal);
        Assert.Contains("\"scripts\"", json, StringComparison.Ordinal);
        Assert.Contains($"\"storageId\": \"{storageId}\"", json, StringComparison.Ordinal);
        Assert.Contains("\"hostServerId\":", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"int32\"", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"int64\"", json, StringComparison.Ordinal);
        Assert.Contains("\"kind\": \"map\"", json, StringComparison.Ordinal);

        var loaded = Assert.IsType<GameRuntime>(await service.LoadAsync("storage", TestCancellation));
        using var lease = loaded;
        var pending = await loaded.QueryAsync(new GetPendingScriptRestartsQuery(), TestCancellation);
        var record = Assert.Single(pending);
        Assert.Equal(TestSetup.Starter.HomeServerId, record.HostServerId);
        Assert.Equal("scripts/hello.cs", record.Filename);
        Assert.Equal(["one", "two"], record.Args);
        Assert.Equal(3, record.Threads);
        Assert.Equal(storageId, record.StorageId);
        Assert.Equal(storage.Count, record.Storage.Count);
        foreach (var (key, expected) in storage)
            AssertStorageEqual(expected, record.Storage[key]);
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_MalformedPersistedStorageValues_ThrowJsonException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        var storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
            .Add("target", new PersistedScriptValue.TextValue("n00dles"))
            .Add("ratio", new PersistedScriptValue.RealValue(1.5d))
            .Add("items", new PersistedScriptValue.ListValue(
            [
                new PersistedScriptValue.TextValue("a"),
                new PersistedScriptValue.Int32Value(2)
            ]));
        var started = await runtime.SendAsync(
            new StartScriptProcessCommand(
                "home",
                "scripts/hello.cs",
                [],
                1,
                1.6d,
                Storage: storage),
            Actor.System,
            TestCancellation);
        Assert.True(started.IsSuccess, started.Message);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(runtime, "valid", TestCancellation);
        var baseline = await File.ReadAllTextAsync(Path.Combine(directory.Path, "valid.json"), TestCancellation);

        var invalidFiles = new Dictionary<string, string>
        {
            ["unknown-kind"] = MutateTarget(baseline, target => target["kind"] = "bogus"),
            ["missing-payload"] = MutateTarget(baseline, target => target.Remove("textValue")),
            ["invalid-marker"] = MutateTarget(baseline, target => target["$storageValue"] = false),
            ["unexpected-property"] = MutateTarget(baseline, target => target["extra"] = true),
            ["wrong-payload-type"] = MutateTarget(baseline, target => target["textValue"] = 5),
            ["null-value"] = MutateStorage(baseline, storageNode => storageNode["target"] = null),
            ["null-list-item"] = MutateStorage(
                baseline,
                storageNode => storageNode["items"]!["items"]!.AsArray()[0] = null),
            ["nonfinite-real"] = MutateStorage(baseline, storageNode => storageNode["ratio"]!["realValue"] = "NaN")
        };

        foreach (var (slot, json) in invalidFiles)
        {
            await File.WriteAllTextAsync(Path.Combine(directory.Path, $"{slot}.json"), json, TestCancellation);
            await Assert.ThrowsAsync<JsonException>(() => service.LoadAsync(slot, TestCancellation));
        }
    }

    [Fact]
    public async Task SaveGameService_LoadAsync_MissingScriptsSection_ThrowsArgumentException()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        var service = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        await service.SaveAsync(runtime, "valid", TestCancellation);
        var root = JsonNode.Parse(
            await File.ReadAllTextAsync(Path.Combine(directory.Path, "valid.json"), TestCancellation))!.AsObject();
        root.Remove("scripts");
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "missing-scripts.json"),
            root.ToJsonString(),
            TestCancellation);

        await Assert.ThrowsAsync<ArgumentException>(() => service.LoadAsync("missing-scripts", TestCancellation));
    }

    [Fact]
    public async Task Terminal_SaveKeepsScriptsRunning_LoadCancelsAndRestartsWithRestoredStorage()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var scriptRuntime = new ScriptRuntime(session);
        using var terminal = new CommandTerminal(session, scriptRuntime, saves);
        var write = await session.SendAsync(
            new WriteFileCommand(
                "scripts/store.cs",
                """
                if (!nb.Storage.ContainsKey("target"))
                {
                    nb.Storage["target"] = "n00dles";
                    nb.Storage["count"] = 41;
                    nb.Storage["items"] = new List<object?> { "a", 2 };
                    nb.Print("ready:fresh");
                }
                else
                {
                    nb.Print($"ready:restored:{nb.Storage["target"]}:{(int)nb.Storage["count"]}:{((List<object?>)nb.Storage["items"]!).Count}");
                }
                await nb.SleepAsync(TimeSpan.FromMinutes(1));
                """),
            Actor.Terminal,
            TestCancellation);
        Assert.True(write.IsSuccess, write.Message);
        using var notifications = new NotificationLog(terminal.Notifications);

        var run = await terminal.ExecuteAsync("run scripts/store.cs -t 2 arg1", TestCancellation);
        Assert.Empty(run);
        await notifications.WaitForAsync(
            entry => entry.Text == "ready:fresh",
            TestCancellation);
        var details = await session.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(details);
        Assert.Single(
            await session.QueryAsync(new GetScriptProcessesQuery(details.ServerId), TestCancellation));
        var usedRam = await session.QueryAsync(new GetServerUsedRamQuery(details.ServerId), TestCancellation);
        Assert.True(usedRam > 0d);

        var saved = await terminal.ExecuteAsync("save slot-1", TestCancellation);
        Assert.Contains(saved, entry => entry.Text == "Saved slot 'slot-1'.");
        Assert.Single(
            await session.QueryAsync(new GetScriptProcessesQuery(details.ServerId), TestCancellation));
        Assert.Equal(
            usedRam,
            await session.QueryAsync(new GetServerUsedRamQuery(details.ServerId), TestCancellation),
            precision: 6);
        using var loadNotifications = new NotificationLog(terminal.Notifications);

        var loaded = await terminal.ExecuteAsync("load slot-1", TestCancellation);

        Assert.Contains(loaded, entry => entry.Text == "Loaded slot 'slot-1'.");
        Assert.NotSame(runtime, session.Active);
        await Assert.ThrowsAsync<ObjectDisposedException>(
            () => runtime.QueryAsync(new GetSaveSnapshotQuery(), TestCancellation));
        await loadNotifications.WaitForAsync(
            entry => entry.Text.StartsWith("Restarted scripts/store.cs on home (PID ", StringComparison.Ordinal),
            TestCancellation);
        await loadNotifications.WaitForAsync(
            entry => entry.Text == "ready:restored:n00dles:41:2",
            TestCancellation);
        var loadedDetails = await session.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(loadedDetails);
        var restarted = Assert.Single(
            await session.QueryAsync(new GetScriptProcessesQuery(loadedDetails.ServerId), TestCancellation));
        Assert.Equal("scripts/store.cs", restarted.Filename);
        Assert.Equal(["arg1"], restarted.Args);
        Assert.Equal(2, restarted.Threads);
        var restoredStorage = await session.QueryAsync(
            new GetScriptStorageQuery(restarted.Pid, ScriptActors.ForProcess(restarted.Pid)),
            TestCancellation);
        Assert.NotNull(restoredStorage);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), restoredStorage["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(41), restoredStorage["count"]);
        await scriptRuntime.SuspendAsync(TestCancellation);
    }

    [Fact]
    public async Task Terminal_Load_RestartFailuresAreReportedAndDoNotBlockOtherRecords()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        using var runtime = CreateRuntime(time);
        using var session = new GameSession(runtime);
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        using var scriptRuntime = new ScriptRuntime(session);
        using var terminal = new CommandTerminal(session, scriptRuntime, saves);
        await WriteFileAsync(session, "scripts/good.cs", "nb.Print(\"good-restart\"); await nb.SleepAsync(TimeSpan.FromMinutes(1));");
        await WriteFileAsync(session, "scripts/gone.cs", "await nb.SleepAsync(TimeSpan.FromMinutes(1));");
        using var notifications = new NotificationLog(terminal.Notifications);
        Assert.Empty(await terminal.ExecuteAsync("run scripts/good.cs", TestCancellation));
        Assert.Empty(await terminal.ExecuteAsync("run scripts/gone.cs", TestCancellation));
        await notifications.WaitForAsync(entry => entry.Text == "Running scripts/gone.cs (PID 2).", TestCancellation);
        var removed = await terminal.ExecuteAsync("rm scripts/gone.cs", TestCancellation);
        Assert.DoesNotContain(removed, entry => entry.Kind == TerminalEntryKind.Error);
        var saved = await terminal.ExecuteAsync("save slot-2", TestCancellation);
        Assert.Contains(saved, entry => entry.Text == "Saved slot 'slot-2'.");
        using var loadNotifications = new NotificationLog(terminal.Notifications);

        var loaded = await terminal.ExecuteAsync("load slot-2", TestCancellation);

        Assert.Contains(loaded, entry => entry.Text == "Loaded slot 'slot-2'.");
        await loadNotifications.WaitForAsync(
            entry => entry.Text.StartsWith("Could not restart scripts/gone.cs on home:", StringComparison.Ordinal),
            TestCancellation);
        await loadNotifications.WaitForAsync(
            entry => entry.Text.StartsWith("Restarted scripts/good.cs on home (PID ", StringComparison.Ordinal),
            TestCancellation);
        await loadNotifications.WaitForAsync(entry => entry.Text == "good-restart", TestCancellation);
        var details = await session.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(details);
        var process = Assert.Single(
            await session.QueryAsync(new GetScriptProcessesQuery(details.ServerId), TestCancellation));
        Assert.Equal("scripts/good.cs", process.Filename);
        await scriptRuntime.SuspendAsync(TestCancellation);
    }

    [Fact]
    public async Task AutosaveRestore_RestartPendingAsync_RestartsPersistedProcessWithStorage()
    {
        using var directory = new TemporaryDirectory();
        var time = new FakeTimeProvider();
        var saves = new SaveGameService(directory.Path, snapshot => CreateRestoredRuntime(time, snapshot));
        var storageId = Guid.NewGuid();
        using (var original = CreateRuntime(time))
        {
            var write = await original.SendAsync(
                new WriteFileCommand(
                    "scripts/startup.cs",
                    """
                    nb.Print($"startup:{nb.Storage["target"]}");
                    await nb.SleepAsync(TimeSpan.FromMinutes(1));
                    """),
                Actor.System,
                TestCancellation);
            Assert.True(write.IsSuccess, write.Message);
            var started = await original.SendAsync(
                new StartScriptProcessCommand(
                    "home",
                    "scripts/startup.cs",
                    [],
                    1,
                    1.7d,
                    StorageId: storageId,
                    Storage: ImmutableDictionary<string, PersistedScriptValue>.Empty
                        .Add("target", new PersistedScriptValue.TextValue("n00dles"))),
                Actor.System,
                TestCancellation);
            Assert.True(started.IsSuccess, started.Message);
            await saves.SaveAsync(original, SaveGameService.AutosaveSlot, TestCancellation);
        }

        var restore = await AutosaveService.RestoreAsync(
            saves,
            () => CreateRuntime(time),
            loadOnStart: true,
            TestCancellation);
        Assert.True(restore.Restored);
        Assert.Null(restore.Error);
        using var session = new GameSession(restore.Game);
        using var scriptRuntime = new ScriptRuntime(session);
        using var terminal = new CommandTerminal(session, scriptRuntime, saves);
        using var notifications = new NotificationLog(terminal.Notifications);

        await scriptRuntime.RestartPendingAsync(TestCancellation);

        await notifications.WaitForAsync(
            entry => entry.Text.StartsWith("Restarted scripts/startup.cs on home (PID ", StringComparison.Ordinal),
            TestCancellation);
        await notifications.WaitForAsync(entry => entry.Text == "startup:n00dles", TestCancellation);
        var details = await session.QueryAsync(new GetServerDetailsQuery("home"), TestCancellation);
        Assert.NotNull(details);
        var process = Assert.Single(
            await session.QueryAsync(new GetScriptProcessesQuery(details.ServerId), TestCancellation));
        Assert.Equal("scripts/startup.cs", process.Filename);
        var storage = await session.QueryAsync(
            new GetScriptStorageQuery(process.Pid, ScriptActors.ForProcess(process.Pid)),
            TestCancellation);
        Assert.NotNull(storage);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), storage["target"]);
        await scriptRuntime.SuspendAsync(TestCancellation);
    }

    private static async Task WriteFileAsync(IGame game, string path, string content)
    {
        var result = await game.SendAsync(
            new WriteFileCommand(path, content),
            Actor.Terminal,
            TestCancellation);
        Assert.True(result.IsSuccess, result.Message);
    }

    private static string MutateTarget(string json, Action<JsonObject> mutate) =>
        MutateStorage(json, storage => mutate(storage["target"]!.AsObject()));

    private static string MutateStorage(string json, Action<JsonObject> mutate)
    {
        var root = JsonNode.Parse(json)!.AsObject();
        var storage = root["scripts"]!.AsArray()[0]!.AsObject()["storage"]!.AsObject();
        mutate(storage);
        return root.ToJsonString();
    }

    private static void AssertStorageEqual(PersistedScriptValue expected, PersistedScriptValue actual)
    {
        Assert.Equal(expected.GetType(), actual.GetType());
        switch ((expected, actual))
        {
            case (PersistedScriptValue.ListValue expectedList, PersistedScriptValue.ListValue actualList):
                Assert.Equal(expectedList.Items.Length, actualList.Items.Length);
                for (var index = 0; index < expectedList.Items.Length; index++)
                    AssertStorageEqual(expectedList.Items[index], actualList.Items[index]);
                break;
            case (PersistedScriptValue.MapValue expectedMap, PersistedScriptValue.MapValue actualMap):
                Assert.Equal(expectedMap.Entries.Count, actualMap.Entries.Count);
                foreach (var (key, expectedValue) in expectedMap.Entries)
                    AssertStorageEqual(expectedValue, actualMap.Entries[key]);
                break;
            default:
                Assert.Equal(expected, actual);
                break;
        }
    }

    private static GameRuntime CreateRuntime(FakeTimeProvider time) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = GameMode.Freeplay },
        LoopOptions,
        time,
        TaskPoolScheduler.Default);

    private static GameRuntime CreateRestoredRuntime(FakeTimeProvider time, GameSnapshot snapshot) => new(
        TestSetup.Starter with { RandomSeed = 0, Mode = GameMode.Freeplay },
        LoopOptions,
        snapshot,
        time,
        TaskPoolScheduler.Default);

    private sealed class NotificationLog : IDisposable
    {
        private readonly ConcurrentQueue<TerminalEntry> entries = new();
        private readonly List<(Func<TerminalEntry, bool> Predicate, TaskCompletionSource<TerminalEntry> Completion)> waiters = [];
        private readonly Lock gate = new();
        private readonly IDisposable subscription;

        public NotificationLog(IObservable<TerminalEntry> notifications)
        {
            subscription = notifications.Subscribe(OnNext);
        }

        public Task<TerminalEntry> WaitForAsync(Func<TerminalEntry, bool> predicate, CancellationToken cancellationToken)
        {
            TaskCompletionSource<TerminalEntry> completion;
            lock (gate)
            {
                foreach (var entry in entries)
                {
                    if (predicate(entry))
                        return Task.FromResult(entry);
                }

                completion = new TaskCompletionSource<TerminalEntry>(TaskCreationOptions.RunContinuationsAsynchronously);
                waiters.Add((predicate, completion));
            }

            return completion.Task.WaitAsync(NotificationTimeout, cancellationToken);
        }

        public void Dispose() => subscription.Dispose();

        private void OnNext(TerminalEntry entry)
        {
            entries.Enqueue(entry);
            lock (gate)
            {
                for (var index = waiters.Count - 1; index >= 0; index--)
                {
                    var waiter = waiters[index];
                    if (!waiter.Predicate(entry))
                        continue;

                    waiters.RemoveAt(index);
                    waiter.Completion.TrySetResult(entry);
                }
            }
        }
    }
}
