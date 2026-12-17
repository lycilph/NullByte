using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Gameplay.Randomness;
using NullByte.Core.Gameplay.ServerActions;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Time;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.Scripting;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Scripting.Runtime;
using NullByte.Scripting.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Scripting.Tests.Runtime;

public sealed class ScriptServiceTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task StartAsync_RootedHostFileWithArgs_RunsAndPublishesOutput()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "hello.cx", ["world"], 1, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.FailureMessage);
        Assert.True(result.Pid > 0);
        await world.WaitForOutputAsync("hello world");
    }

    [Fact]
    public async Task StartAsync_Arguments_AreAvailableThroughNbArgsWithoutModification()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "args.cx", ["first", "hello world", ""], 1, TestContext.Current.CancellationToken);

        Assert.True(result.Succeeded, result.FailureMessage);
        await world.WaitForOutputAsync("count=3");
        await world.WaitForOutputAsync("[first]|[hello world]|[]");
    }

    [Fact]
    public async Task StartAsync_ScriptWithoutHostnameArgument_TargetsHostServer()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var result = await world.Service.StartAsync(
            "other", "remote.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await WaitForConditionAsync(() => world.Game.Current.Operations.Any(operation => operation.Type == "hack"));
        Assert.Equal("other", world.Game.Current.Operations.Single().Target);

        await AdvanceUntilAsync(timeProvider, () => world.OutputContains("other"));
        Assert.True(world.Game.Current.PlayerMoney > 0);
    }

    [Fact]
    public async Task StartAsync_HostWithoutRootAccess_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "victim", "hello.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("root access", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(world.Service.ProcessesRunning("victim"));
    }

    [Fact]
    public async Task StartAsync_UnknownFile_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "missing.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("not found", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StartAsync_UnknownServer_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "no-such-server", "hello.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task StartAsync_ScriptExceedingHostRam_Fails()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "big.cx", [], 1, TestContext.Current.CancellationToken);

        Assert.False(result.Succeeded);
        Assert.Contains("RAM", result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(world.Service.ProcessesRunning("foodnstuff"));
    }

    [Fact]
    public async Task MeasureRamAsync_PrintOnlyScript_ReturnsBasePlusPrintCost()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamAsync(
            "foodnstuff", "hello.cx", TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6 + 0.1, measured.RamCost, precision: 6);
        Assert.Equal(
            [new ScriptRamComponentInfo("Base script cost", 1.6), new ScriptRamComponentInfo("Print()", 0.1)],
            measured.Breakdown);
    }

    [Fact]
    public async Task MeasureRamAsync_EditorBuffer_UsesUnsavedSourceInsteadOfSavedFile()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamAsync(
            "foodnstuff", "hello.cx", "var value = 42;", TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6, measured.RamCost, precision: 6);
        Assert.DoesNotContain(measured.Breakdown, component => component.Label == "Print()");
    }

    [Fact]
    public async Task MeasureRamAsync_EditorBuffer_DoesNotRequirePrimaryFileInVfs()
    {
        await using var world = CreateWorld();
        var measured = await world.Service.MeasureRamAsync(
            "foodnstuff", "deleted.cx", "var value = 42;", TestContext.Current.CancellationToken);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6, measured.RamCost, precision: 6);
    }

    [Fact]
    public async Task Kill_RunningHackProcess_CancelsOperationAndReleasesRam()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);
        Assert.True(world.Service.GetUsedRam("foodnstuff") > 0);
        Assert.True(world.Service.ScriptRunning("hack.cx", "foodnstuff"));

        Assert.True(world.Service.Kill(started.Pid));
        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await WaitForConditionAsync(() => world.Game.Current.Operations.IsEmpty);
        await WaitForConditionAsync(() => world.Service.GetUsedRam("foodnstuff") == 0);

        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
        Assert.Equal(0m, world.Game.Current.PlayerMoney);
        Assert.Empty(world.Game.Current.Operations);
    }


    [Fact]
    public async Task ProcessTerminated_WhenScriptIsKilled_IsRaisedAfterRamIsReleased()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var terminated = new TaskCompletionSource<ScriptProcessInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        world.Service.ProcessTerminated += info => terminated.TrySetResult(info);

        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);

        Assert.True(world.Service.Kill(started.Pid));
        var info = await terminated.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(started.Pid, info.Pid);
        Assert.Equal(ScriptProcessState.Killed, info.State);
        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
    }


    [Fact]
    public async Task ProcessTerminated_WhenScriptCompletes_IsRaisedAfterExecutionFinishes()
    {
        await using var world = CreateWorld();
        var terminated = new TaskCompletionSource<ScriptProcessInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        world.Service.ProcessTerminated += info => terminated.TrySetResult(info);

        var started = await world.Service.StartAsync(
            "foodnstuff", "hello.cx", ["world"], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        var info = await terminated.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(started.Pid, info.Pid);
        Assert.Equal(ScriptProcessState.Completed, info.State);
        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
    }

    [Fact]
    public async Task Kill_RunningProcess_RaisesProcessKilled()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var killed = new TaskCompletionSource<ScriptProcessInfo>(TaskCreationOptions.RunContinuationsAsynchronously);
        world.Service.ProcessKilled += info => killed.TrySetResult(info);

        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);

        Assert.True(world.Service.Kill(started.Pid));
        var info = await killed.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

        Assert.Equal(started.Pid, info.Pid);
        Assert.Equal(ScriptProcessState.Killed, info.State);
    }

    [Fact]
    public async Task StartAsync_UnawaitedChildTask_CannotStartGameplayAfterParentCompletes()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "fire-and-forget.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await Task.Delay(150, TestContext.Current.CancellationToken);

        Assert.Empty(world.Game.Current.Operations);
        Assert.Equal(0m, world.Game.Current.PlayerMoney);
    }

    [Fact]
    public async Task RunAsync_FromRunningScript_StartsChildOnSameHost()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "parent.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await world.WaitForOutputAsync("child ran");
        await world.WaitForOutputAsync("parent-ok");
    }

    [Fact]
    public async Task StartAsync_ScriptIncludingLibrary_RunsIncludedCode()
    {
        await using var world = CreateWorld();
        var result = await world.Service.StartAsync(
            "foodnstuff", "libmain.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(result.Succeeded, result.FailureMessage);

        await world.WaitForOutputAsync("from-lib");
    }

    [Fact]
    public async Task StartAsync_AfterSessionReplacement_CancelsRunningProcesses()
    {
        var timeProvider = new ManualTimeProvider();
        await using var world = CreateWorld(timeProvider);
        var replacement = CreateGame(new ManualTimeProvider());
        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await WaitForConditionAsync(() => world.Game.Current.Operations.Length == 1);

        await world.Session.ReplaceAsync(replacement);

        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 0);
        await WaitForConditionAsync(() => world.Game.Current.Operations.IsEmpty);
        await WaitForConditionAsync(() => world.Service.GetUsedRam("foodnstuff") == 0);
        Assert.Equal(0, world.Service.GetUsedRam("foodnstuff"));
    }

    [Fact]
    public async Task CaptureProcesses_RunningScript_ReturnsItsLaunchRecord()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", ["a", "b"], 2, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);

        var record = Assert.Single(world.Service.CaptureProcesses());

        Assert.Equal(await HostIdAsync(world, "foodnstuff"), record.HostServerId);
        Assert.Equal("hack.cx", record.Filename);
        Assert.Equal(["a", "b"], record.Args.ToArray());
        Assert.Equal(2, record.Threads);
    }

    [Fact]
    public async Task CaptureProcesses_ProcessesFinishedOrKilled_ReturnsNothing()
    {
        await using var world = CreateWorld();
        var finished = await world.Service.StartAsync(
            "foodnstuff", "hello.cx", ["done"], 1, TestContext.Current.CancellationToken);
        var running = await world.Service.StartAsync(
            "foodnstuff", "hack.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(finished.Succeeded, finished.FailureMessage);
        Assert.True(running.Succeeded, running.FailureMessage);
        await world.WaitForOutputAsync("hello done");

        Assert.True(world.Service.Kill(running.Pid));

        await WaitForConditionAsync(() => world.Service.CaptureProcesses().Count == 0);
    }

    [Fact]
    public async Task CaptureProcesses_ChildOfRunningScript_IsLeftOutBecauseItsParentLaunchesItAgain()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "supervisor.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await world.WaitForOutputAsync("spawned");
        Assert.Equal(2, world.Service.ProcessesRunning("foodnstuff").Count);

        var record = Assert.Single(world.Service.CaptureProcesses());

        Assert.Equal("supervisor.cx", record.Filename);
    }

    [Fact]
    public async Task CaptureProcesses_ChildOfFinishedScript_IsKept()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "spawner.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await world.WaitForOutputAsync("spawned");
        await WaitForConditionAsync(() => world.Service.ProcessesRunning("foodnstuff").Count == 1);

        var record = Assert.Single(world.Service.CaptureProcesses());

        Assert.Equal("hack.cx", record.Filename);
    }

    [Fact]
    public async Task CaptureProcesses_RunningScriptWithStorage_IncludesStorageAndStableId()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "stored.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await world.WaitForOutputAsync("stored ready");

        var record = Assert.Single(world.Service.CaptureProcesses());

        Assert.NotEqual(Guid.Empty, record.StorageId);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), record.Storage["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(41), record.Storage["count"]);
    }

    [Fact]
    public async Task CaptureProcesses_ProcessesFinishedOrKilled_ReturnsNothingWithStorage()
    {
        await using var world = CreateWorld();
        var started = await world.Service.StartAsync(
            "foodnstuff", "stored.cx", [], 1, TestContext.Current.CancellationToken);
        Assert.True(started.Succeeded, started.FailureMessage);
        await world.WaitForOutputAsync("stored ready");

        Assert.True(world.Service.Kill(started.Pid));
        await WaitForConditionAsync(() => world.Service.CaptureProcesses().Count == 0);
    }

    [Fact]
    public async Task StartAsync_TwoProcessesOfSameScript_KeepSeparateStorage()
    {
        await using var world = CreateWorld();
        var first = await world.Service.StartAsync(
            "foodnstuff", "counter.cx", ["first"], 1, TestContext.Current.CancellationToken);
        Assert.True(first.Succeeded, first.FailureMessage);
        await world.WaitForOutputAsync("first:1");

        var second = await world.Service.StartAsync(
            "foodnstuff", "counter.cx", ["second"], 1, TestContext.Current.CancellationToken);
        Assert.True(second.Succeeded, second.FailureMessage);
        await world.WaitForOutputAsync("second:1");

        var records = world.Service.CaptureProcesses();
        Assert.Equal(2, records.Count);
        Assert.NotEqual(records[0].StorageId, records[1].StorageId);
        Assert.All(records, record =>
            Assert.Equal(new PersistedScriptValue.Int64Value(1), record.Storage["runs"]));
    }

    [Fact]
    public async Task BeginRestart_RecordWithStorage_RestoresStorageAndKeepsStorageId()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "foodnstuff");
        var storageId = Guid.NewGuid();
        var record = new PersistedScriptProcess(hostId, "restoreprint.cx", [], 1)
        {
            StorageId = storageId,
            Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("target", new PersistedScriptValue.TextValue("first"))
        };

        world.Service.BeginRestart([record]);

        await world.WaitForOutputAsync("restored first");
        await WaitForConditionAsync(() => world.Service.CaptureProcesses().Count == 1 &&
            world.Service.CaptureProcesses()[0].Storage
                .GetValueOrDefault("target") is PersistedScriptValue.TextValue { Value: "second" });

        var captured = Assert.Single(world.Service.CaptureProcesses());
        Assert.Equal(storageId, captured.StorageId);
        Assert.Equal(new PersistedScriptValue.TextValue("second"), captured.Storage["target"]);
    }

    [Fact]
    public async Task BeginRestart_Int32Storage_ScriptCanCastStoredCounterBackToInt()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "foodnstuff");
        var record = new PersistedScriptProcess(hostId, "cast.cx", [], 1)
        {
            Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("iteration", new PersistedScriptValue.Int32Value(41))
        };

        world.Service.BeginRestart([record]);

        await world.WaitForOutputAsync("iteration 41");
        await WaitForConditionAsync(() => world.Service.CaptureProcesses().Count == 1 &&
            world.Service.CaptureProcesses()[0].Storage
                .GetValueOrDefault("iteration") is PersistedScriptValue.Int32Value { Value: 42 });
    }

    [Fact]
    public async Task BeginRestart_Int64Storage_ScriptCanCastStoredCounterBackToLong()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "foodnstuff");
        var record = new PersistedScriptProcess(hostId, "longcast.cx", [], 1)
        {
            Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("iteration", new PersistedScriptValue.Int64Value(41))
        };

        world.Service.BeginRestart([record]);

        await world.WaitForOutputAsync("iteration 41");
        await WaitForConditionAsync(() => world.Service.CaptureProcesses().Count == 1 &&
            world.Service.CaptureProcesses()[0].Storage
                .GetValueOrDefault("iteration") is PersistedScriptValue.Int64Value { Value: 42 });
    }

    [Fact]
    public async Task BeginRestart_ValidRecord_StartsTheScriptAnewAndReportsTheOutcome()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "foodnstuff");

        world.Service.BeginRestart([new PersistedScriptProcess(hostId, "hello.cx", ["again"], 1)]);

        await WaitForConditionAsync(() => world.RestartOutcomes.Count == 1);
        var outcome = Assert.Single(world.RestartOutcomes);
        Assert.True(outcome.Result.Succeeded, outcome.Result.FailureMessage);
        Assert.Equal("foodnstuff", outcome.Hostname);
        Assert.Contains("Restarted hello.cx on foodnstuff", outcome.Describe());
        await world.WaitForOutputAsync("hello again");
    }

    [Fact]
    public async Task BeginRestart_WhenSessionIsReplacedDuringPreparation_DoesNotLaunchIntoReplacement()
    {
        var originalGame = (Game)CreateGame(new ManualTimeProvider());
        var blockingGame = new BlockingQueryGame(originalGame);
        var session = new GameSession(blockingGame);
        var service = new ScriptService(session);
        var replacement = CreateGame(new ManualTimeProvider());
        var attempted = new TaskCompletionSource<ScriptRestartOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        service.ProcessRestartAttempted += outcome => attempted.TrySetResult(outcome);

        try
        {
            var host = await originalGame.QueryAsync(
                new GetServerDetailsByHostnameQuery("foodnstuff"), TestContext.Current.CancellationToken);
            service.BeginRestart([new PersistedScriptProcess(host!.Id, "hello.cx", ["stale"], 1)]);

            await blockingGame.QueryStarted.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);
            await session.ReplaceAsync(replacement);
            blockingGame.ReleaseQuery();

            var outcome = await attempted.Task.WaitAsync(WaitLimit, TestContext.Current.CancellationToken);

            Assert.False(outcome.Result.Succeeded);
            Assert.Contains("active game changed", outcome.Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(service.ProcessesRunning("foodnstuff"));
        }
        finally
        {
            blockingGame.ReleaseQuery();
            service.Dispose();
            await session.DisposeAsync();
            await originalGame.DisposeAsync();
        }
    }

    [Fact]
    public async Task BeginRestart_RecordWhoseFileIsGone_ReportsFailureAndRestartsTheRest()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "foodnstuff");

        world.Service.BeginRestart(
        [
            new PersistedScriptProcess(hostId, "missing.cx", [], 1),
            new PersistedScriptProcess(hostId, "hello.cx", ["next"], 1)
        ]);

        await WaitForConditionAsync(() => world.RestartOutcomes.Count == 2);
        var outcomes = world.RestartOutcomes;
        Assert.False(outcomes[0].Result.Succeeded);
        Assert.Contains("not found", outcomes[0].Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Could not restart missing.cx", outcomes[0].Describe());
        Assert.True(outcomes[1].Result.Succeeded, outcomes[1].Result.FailureMessage);
        await world.WaitForOutputAsync("hello next");
    }

    [Fact]
    public async Task BeginRestart_HostServerNoLongerExists_ReportsFailure()
    {
        await using var world = CreateWorld();

        world.Service.BeginRestart([new PersistedScriptProcess(Guid.NewGuid(), "hello.cx", [], 1)]);

        await WaitForConditionAsync(() => world.RestartOutcomes.Count == 1);
        var outcome = Assert.Single(world.RestartOutcomes);
        Assert.False(outcome.Result.Succeeded);
        Assert.Null(outcome.Hostname);
        Assert.Contains("no longer exists", outcome.Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task BeginRestart_HostWithoutRootAccess_ReportsFailure()
    {
        await using var world = CreateWorld();
        var hostId = await HostIdAsync(world, "victim");

        world.Service.BeginRestart([new PersistedScriptProcess(hostId, "hello.cx", [], 1)]);

        await WaitForConditionAsync(() => world.RestartOutcomes.Count == 1);
        var outcome = Assert.Single(world.RestartOutcomes);
        Assert.False(outcome.Result.Succeeded);
        Assert.Contains("root access", outcome.Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(world.Service.ProcessesRunning("victim"));
    }

    private static async Task<Guid> HostIdAsync(World world, string hostname)
    {
        var details = await world.Session.Queries.QueryAsync(
            new GetServerDetailsByHostnameQuery(hostname), TestContext.Current.CancellationToken);
        return details!.Id;
    }

    private static async Task WaitForConditionAsync(Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        while (!condition())
            await Task.Delay(10, timeout.Token);
    }

    private static async Task AdvanceUntilAsync(ManualTimeProvider timeProvider, Func<bool> condition)
    {
        using var timeout = new CancellationTokenSource(WaitLimit);
        while (!condition())
        {
            timeProvider.Advance(TimeSpan.FromMilliseconds(250));
            await Task.Delay(10, timeout.Token);
        }
    }

    private sealed class BlockingQueryGame(IGame inner) : IGame, IGameQueries
    {
        private readonly IGameQueries queries = (IGameQueries)inner;
        private int blockNextServerDetailsQuery = 1;

        public TaskCompletionSource QueryStarted { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        private TaskCompletionSource ContinueQuery { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public GameDynamicView Current => inner.Current;
        public IObservable<GameDynamicView> Views => inner.Views;
        public IObservable<GameEvent> Events => inner.Events;
        public GameClock Clock => inner.Clock;

        public Task<CommandResult<TResult>> SubmitAsync<TResult>(
            ICommand<TResult> command,
            Actor actor,
            CancellationToken cancellationToken = default) =>
            inner.SubmitAsync(command, actor, cancellationToken);

        public async Task<TResult> QueryAsync<TResult>(
            IGameQuery<TResult> query,
            CancellationToken cancellationToken = default)
        {
            if (query is GetServerDetailsQuery && Interlocked.Exchange(ref blockNextServerDetailsQuery, 0) == 1)
            {
                QueryStarted.TrySetResult();
                await ContinueQuery.Task.WaitAsync(cancellationToken);
            }

            return await queries.QueryAsync(query, cancellationToken);
        }

        public void ReleaseQuery() => ContinueQuery.TrySetResult();

        // The wrapped runtime is disposed explicitly by the test after the session is finished.
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class World : IAsyncDisposable
    {
        private readonly List<string> output = [];
        private readonly List<ScriptRestartOutcome> restartOutcomes = [];
        private readonly object outputGate = new();

        public required Game Game { get; init; }
        public required GameSession Session { get; init; }
        public required ScriptService Service { get; init; }

        public bool OutputContains(string line)
        {
            lock (outputGate)
                return output.Contains(line);
        }

        public async Task WaitForOutputAsync(string line) =>
            await WaitForConditionAsync(() => OutputContains(line));

        public void RecordOutput(string line)
        {
            lock (outputGate)
                output.Add(line);
        }

        public IReadOnlyList<ScriptRestartOutcome> RestartOutcomes
        {
            get
            {
                lock (outputGate)
                    return restartOutcomes.ToArray();
            }
        }

        public void RecordRestart(ScriptRestartOutcome outcome)
        {
            lock (outputGate)
                restartOutcomes.Add(outcome);
        }

        public async ValueTask DisposeAsync()
        {
            Service.Dispose();
            await Session.DisposeAsync();
        }
    }

    private static World CreateWorld(ManualTimeProvider? timeProvider = null)
    {
        var game = CreateGame(timeProvider ?? new ManualTimeProvider());
        var session = new GameSession(game);
        var service = new ScriptService(session);
        var world = new World { Game = (Game)game, Session = session, Service = service };
        service.ProcessOutput += (_, line) => world.RecordOutput(line);
        service.ProcessRestartAttempted += world.RecordRestart;
        return world;
    }

    private static IGame CreateGame(TimeProvider timeProvider)
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8, true);
        var foodnstuff = new Server(
            new ServerId(Guid.NewGuid()), "foodnstuff", 100, 10_000, 1, 1, 8, true, growthParameter: 50);
        var other = new Server(
            new ServerId(Guid.NewGuid()), "other", 500, 1_000, 1, 10, 8, true,
            ports: [ServerPort.Ssh], requiredPorts: 1);
        var victim = new Server(
            new ServerId(Guid.NewGuid()), "victim", 0, 1_000, 1, 10, 8, false);
        var secret = new Server(new ServerId(Guid.NewGuid()), "secret", 500, 1_000, 1, 10, 8, true);
        network.AddServer(home);
        network.AddServer(foodnstuff);
        network.AddServer(other);
        network.AddServer(victim);
        network.AddServer(secret);
        network.Connect(home.Id, foodnstuff.Id);
        network.Connect(foodnstuff.Id, other.Id);

        var player = new Player(0, foodnstuff.Id);
        player.DiscoverServer(other.Id);
        player.DiscoverServer(victim.Id);
        var state = new GameState(player, network, DateTimeOffset.UtcNow);

        state.FileSystem.WriteFile(foodnstuff.Id, "hello.cx", """
            nb.Print($"hello {args[0]}");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "args.cx", """
            nb.Print($"count={nb.Args.Count}");
            nb.Print(string.Join("|", nb.Args.Select(argument => $"[{argument}]")));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "stored.cx", """
            nb.Storage["target"] = "n00dles";
            nb.Storage["count"] = 41;
            nb.Print("stored ready");
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "counter.cx", """
            var runs = nb.Storage.TryGetValue("runs", out var stored) ? (long)stored + 1 : 1L;
            nb.Storage["runs"] = runs;
            nb.Print($"{args[0]}:{runs}");
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "cast.cx", """
            var iteration = 0;
            if (nb.Storage.TryGetValue("iteration", out var last))
            {
                iteration = (int)last;
            }
            nb.Print($"iteration {iteration}");
            nb.Storage["iteration"] = iteration + 1;
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "longcast.cx", """
            var iteration = 0L;
            if (nb.Storage.TryGetValue("iteration", out var last))
            {
                iteration = (long)last;
            }
            nb.Print($"iteration {iteration}");
            nb.Storage["iteration"] = iteration + 1L;
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "restoreprint.cx", """
            nb.Print(nb.Storage.TryGetValue("target", out var target) ? $"restored {target}" : "restored none");
            nb.Storage["target"] = "second";
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "hack.cx", """
            await nb.Server.HackAsync();
            nb.Print("hack done");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "child.cx", """
            nb.Print("child ran");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "parent.cx", """
            var pid = await nb.Process.RunAsync("child.cx");
            nb.Print(pid > 0 ? "parent-ok" : "parent-fail");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "supervisor.cx", """
            var pid = await nb.Process.RunAsync("hack.cx");
            nb.Print(pid > 0 ? "spawned" : "spawn-failed");
            await nb.SleepAsync(TimeSpan.FromMinutes(10));
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "spawner.cx", """
            var pid = await nb.Process.RunAsync("hack.cx");
            nb.Print(pid > 0 ? "spawned" : "spawn-failed");
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "fire-and-forget.cx", """
            async Task Later()
            {
                await Task.Delay(50);
                await nb.Server.HackAsync();
            }
            _ = Later();
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "lib.cx", """
            public static class Lib { public static string Value() => "from-lib"; }
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "libmain.cx", """
            #include "lib.cx"
            nb.Print(Lib.Value());
            """);
        state.FileSystem.WriteFile(foodnstuff.Id, "big.cx", """
            await nb.Server.HackAsync();
            await nb.Server.GrowAsync();
            await nb.Server.WeakenAsync();
            await nb.Server.BackdoorAsync();
            await nb.SleepAsync(TimeSpan.FromSeconds(1));
            await nb.Network.ScanAsync();
            await nb.Server.GetServerMoneyAvailableAsync();
            await nb.Server.GetServerMaxMoneyAsync();
            await nb.Server.GetServerSecurityLevelAsync();
            await nb.Server.GetServerMinSecurityLevelAsync();
            await nb.Server.GetServerRequiredHackingLevelAsync();
            await nb.Server.GetServerNumPortsRequiredAsync();
            await nb.Server.GetServerPortsAsync();
            await nb.Server.GetServerMaxRamAsync();
            await nb.Server.GetServerUsedRamAsync();
            await nb.Server.HasRootAccessAsync();
            await nb.Server.NukeAsync();
            await nb.Server.OpenPortAsync("ssh");
            nb.Print("big");
            """);
        state.FileSystem.WriteFile(other.Id, "remote.cx", """
            var result = await nb.Server.HackAsync();
            nb.Print(result.Hostname);
            """);
        state.FileSystem.WriteFile(victim.Id, "hello.cx", """
            nb.Print("victim hello");
            """);

        var handlers = new CommandHandlerRegistry();
        var balance = new BalanceConfig
        {
            HackTimeMultiplier = 0.1,
            HackDifficultyFactor = 0,
            HackDifficultyBase = 1,
            HackSkillBase = 0
        };
        var skills = new SkillFormulas(balance);
        var formulas = new ServerOperationFormulas(balance, skills);
        var mechanics = new ServerActionMechanics(formulas, new FixedRandomSource().NextDouble);
        handlers.Register<HackCommand, HackResult>(new HackCommandHandler(formulas, mechanics));
        handlers.Register<GrowCommand, GrowResult>(new GrowCommandHandler(formulas, mechanics));
        handlers.Register<WeakenCommand, WeakenResult>(new WeakenCommandHandler(formulas, mechanics));
        handlers.Register<BackdoorCommand, BackdoorResult>(new BackdoorCommandHandler(formulas, mechanics));
        handlers.Register<SleepCommand, bool>(new SleepCommandHandler());
        var catalog = new ProgramCatalog(
        [
            new("nuke", "NUKE", "Gain root access.", 100m, ["action.nuke"]),
            new("brutessh", "BruteSSH", "Open SSH.", 1_000m, ["port.ssh"])
        ],
        new GameplayProgressionCatalog(
            new[]
            {
                "action.nuke", "port.ssh", "network.inspect", "network.scan", "player.profile",
                "scripts.execute", "scripts.inspect", "scripts.control", "botnet.inspect", "cloud.inspect",
                "activities.manage", "factions.inspect", "augmentations.inspect"
            }.Select(id => new ProgressionCapability(id, id, id, true, null)).ToImmutableArray(),
            [],
            []));
        var capabilityAvailability = new CapabilityAvailability(catalog);
        handlers.Register<NukeCommand, NukeResult>(new NukeCommandHandler(skills, catalog));
        handlers.Register<OpenServerPortCommand, PortOpeningResult>(new OpenServerPortCommandHandler(catalog));
        handlers.Register<CancelOwnedOperationsCommand, int>(new CancelOwnedOperationsCommandHandler());

        var queries = new GameQueryHandlerRegistry();
        queries.Register(new GetPlayerProfileQueryHandler());
        queries.Register(new GetNetworkOverviewQueryHandler());
        queries.Register(new GetServerDetailsQueryHandler());
        queries.Register(new GetServerDetailsByHostnameQueryHandler());
        queries.Register(new GetFileContentQueryHandler());

        return new Game(
            state,
            handlers,
            AllowAllActorPolicy.Instance,
            options: new GameRuntimeOptions(
                fixedStepDuration: TimeSpan.FromMilliseconds(10),
                timeProvider: timeProvider),
            queryHandlers: queries,
            activityCatalog: ActivityCatalog.Empty,
            progressionCatalog: catalog.Progression,
            capabilityAvailability: capabilityAvailability);
    }

    private sealed class FixedRandomSource : IRandomSource
    {
        public double NextDouble() => 0;
    }
}
