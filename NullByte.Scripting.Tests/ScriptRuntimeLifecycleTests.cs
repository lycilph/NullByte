using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Scripting.Tests.Infrastructure;
using System.Collections.Immutable;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

namespace NullByte.Scripting.Tests;

public sealed class ScriptRuntimeLifecycleTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StartAsync_FileProcess_EmitsStartedReservesRamAndRunsOnGameTime()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        var startedEvent = new TaskCompletionSource<ScriptStarted>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var events = game.Events.OfType<ScriptStarted>()
            .Subscribe(gameEvent => startedEvent.TrySetResult(gameEvent));
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/lifecycle.cs",
            """
            nb.Print("begin");
            await nb.SleepAsync(TimeSpan.FromMilliseconds(100));
            nb.Print("end");
            """,
            Cancellation);

        var result = await runtime.StartAsync(
            " home ",
            "/scripts/lifecycle.cs",
            [],
            2,
            Cancellation);

        Assert.True(result.Succeeded, result.FailureMessage);
        Assert.Equal(1, result.Pid);
        Assert.Empty(result.Diagnostics);
        var started = await notifications.WaitForAsync<ScriptStartedNotification>(
            item => item.Pid == result.Pid,
            Cancellation);
        Assert.Equal("home", started.Hostname);
        Assert.Equal("scripts/lifecycle.cs", started.Filename);
        Assert.Equal(2, started.Threads);
        Assert.Equal((1.6 + 0.1 + 0.1) * 2, started.RamCost, precision: 6);

        var startedCoreEvent = await startedEvent.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        Assert.Equal(result.Pid, startedCoreEvent.ProcessId);
        Assert.Equal("home", startedCoreEvent.Hostname);
        Assert.Equal("scripts/lifecycle.cs", startedCoreEvent.Filename);
        Assert.Equal(2, startedCoreEvent.Threads);
        Assert.Equal((1.6 + 0.1 + 0.1) * 2, startedCoreEvent.RamCost, precision: 6);

        var processes = await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation);
        var process = Assert.Single(processes);
        Assert.Equal(result.Pid, process.Pid);
        Assert.Equal(2, process.Threads);
        Assert.Equal((1.6 + 0.1 + 0.1) * 2, process.RamCost, precision: 6);
        Assert.Equal(process.RamCost, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation), precision: 6);
        Assert.Equal(process.RamCost, runtime.GetUsedRam("home"), precision: 6);
        Assert.Single(runtime.ProcessesRunning("home"));

        await notifications.WaitForOutputAsync("begin", Cancellation);
        Assert.DoesNotContain("end", notifications.OutputLines);
        await ScriptTestHelpers.WaitForScriptOperationAsync(game, result.Pid, Cancellation);

        await ScriptTestHelpers.AdvanceAsync(game, time, TimeSpan.FromMilliseconds(150), Cancellation);
        await notifications.WaitForOutputAsync("end", Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("home").Count == 0 && runtime.GetUsedRam("home") == 0d,
            Cancellation,
            "process completion cleanup");
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task StartAsync_TutorialFirstScript_UnlocksBeforeFirstApiCall()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Mode = GameMode.Tutorial,
            InitialUnlocks = [UnlockIds.ScriptsExecute]
        };
        using var game = new GameRuntime(
            setup,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 1024,
                MaxBatchSize = 32
            },
            new FakeTimeProvider(),
            TaskPoolScheduler.Default);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/first.cs",
            """
            var nodes = await nb.Botnet.NumberOfNodesAsync();
            nb.Print($"BOTNET:{nodes}");
            """,
            Cancellation);

        var result = await runtime.StartAsync("home", "scripts/first.cs", [], 1, Cancellation);

        Assert.True(result.Succeeded, result.FailureMessage);
        var output = await notifications.WaitForOutputAsync("BOTNET:0", Cancellation);
        Assert.Equal(result.Pid, output.Pid);
        Assert.Contains(UnlockIds.ScriptsInspect, game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ScriptsControl, game.Current.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.BotnetInspect, game.Current.Unlocks.Unlocked);
    }

    [Fact]
    public async Task StartAsync_CompilationErrorsBlockExecutionAndWarningsDoNot()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/bad.cs",
            """
            nb.Print("never");
            this is not valid C#;
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/warn.cs",
            """
            #warning keep-going
            nb.Print("warned");
            """,
            Cancellation);

        var bad = await runtime.StartAsync("home", "scripts/bad.cs", [], 1, Cancellation);

        Assert.False(bad.Succeeded);
        Assert.Equal(0, bad.Pid);
        Assert.Contains(bad.Diagnostics, diagnostic => diagnostic.Line == 2);
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        Assert.DoesNotContain("never", notifications.OutputLines);

        var warning = await runtime.StartAsync("home", "scripts/warn.cs", [], 1, Cancellation);

        Assert.True(warning.Succeeded, warning.FailureMessage);
        Assert.Contains(warning.Diagnostics, diagnostic =>
            diagnostic.Id == "CS1030" &&
            diagnostic.Severity == NullByte.Scripting.Compilation.ScriptDiagnosticSeverity.Warning);
        await notifications.WaitForOutputAsync("warned", Cancellation);
    }

    [Fact]
    public async Task StartAsync_LaunchRejections_CreateNoProcessOrRamReservation()
    {
        var setup = TestSetup.Starter with
        {
            Mode = GameMode.Freeplay,
            Servers =
            [
                .. TestSetup.Starter.Servers.Select(server =>
                    server.Hostname == "n00dles"
                        ? server with { StartingRootAccess = false }
                        : server)
            ]
        };
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var noRootGame = new GameRuntime(
            setup,
            new GameLoopOptions { FixedStep = TimeSpan.FromMilliseconds(50), MaxStepsPerIteration = 1024, MaxBatchSize = 32 },
            new FakeTimeProvider(),
            TaskPoolScheduler.Default);
        using var runtime = new ScriptRuntime(game);
        using var noRootRuntime = new ScriptRuntime(noRootGame);
        await ScriptTestHelpers.ScanAsync(game, Cancellation);
        await ScriptTestHelpers.ScanAsync(noRootGame, Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/cheap.cs",
            """nb.Print("x");""",
            Cancellation);

        var unknown = await runtime.StartAsync("missing", "scripts/cheap.cs", [], 1, Cancellation);
        var missingFile = await runtime.StartAsync("home", "scripts/missing.cs", [], 1, Cancellation);
        var invalidThreads = await runtime.StartAsync("home", "scripts/cheap.cs", [], 0, Cancellation);
        var invalidArguments = await runtime.StartAsync("home", "scripts/cheap.cs", [null!], 1, Cancellation);
        var ramExceeded = await runtime.StartAsync("home", "scripts/cheap.cs", [], 5, Cancellation);
        var noRoot = await noRootRuntime.StartAsync("n00dles", "hello.cs", [], 1, Cancellation);

        Assert.False(unknown.Succeeded);
        Assert.Contains("does not exist", unknown.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(missingFile.Succeeded);
        Assert.Contains("not found", missingFile.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(invalidThreads.Succeeded);
        Assert.Equal("invalid-threads", invalidThreads.RejectionCode);
        Assert.False(invalidArguments.Succeeded);
        Assert.Equal("invalid-arguments", invalidArguments.RejectionCode);
        Assert.False(ramExceeded.Succeeded);
        Assert.Equal("script-ram-exceeded", ramExceeded.RejectionCode);
        Assert.Contains("RAM", ramExceeded.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(noRoot.Succeeded);
        Assert.Contains("root access", noRoot.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Empty(await noRootGame.QueryAsync(new GetScriptProcessesQuery(TestSetup.N00dlesId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task KillAsync_CancelsOwnedOperationAndReleasesRamAfterCleanup()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.ScanAsync(game, Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/hack.cs",
            """
            await nb.Server.HackAsync("n00dles", 1);
            nb.Print("done");
            """,
            Cancellation);
        var startedResult = await runtime.StartAsync("home", "scripts/hack.cs", [], 1, Cancellation);
        Assert.True(startedResult.Succeeded, startedResult.FailureMessage);
        var pid = startedResult.Pid;
        await ScriptTestHelpers.WaitUntilAsync(
            () => !game.Current.Operations.Active.IsDefaultOrEmpty,
            Cancellation,
            "script operation");
        var active = Assert.Single(game.Current.Operations.Active);
        Assert.Equal(Actor.Script($"process-{pid}"), active.Owner);
        Assert.Equal("n00dles", active.TargetHostname);
        Assert.True(runtime.GetUsedRam("home") > 0d);
        var canceledEvent = new TaskCompletionSource<OperationCanceled>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var events = game.Events.OfType<OperationCanceled>()
            .Subscribe(gameEvent => canceledEvent.TrySetResult(gameEvent));

        var killed = await runtime.KillAsync(pid, Cancellation);

        Assert.True(killed);
        var canceledNotification = await notifications.WaitForAsync<ScriptCanceledNotification>(
            item => item.Pid == pid,
            Cancellation);
        Assert.Equal("home", canceledNotification.Hostname);
        Assert.Equal("scripts/hack.cs", canceledNotification.Filename);
        var operationCanceled = await canceledEvent.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        Assert.Equal(active.Id, operationCanceled.OperationId);
        Assert.Equal(Actor.Script($"process-{pid}"), operationCanceled.Owner);
        Assert.Empty(game.Current.Operations.Active);
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        Assert.Equal(0d, runtime.GetUsedRam("home"));
        Assert.DoesNotContain("done", notifications.OutputLines);
        Assert.DoesNotContain(notifications.All, item => item is ScriptFailedNotification);

        await ScriptTestHelpers.AdvanceAsync(game, time, active.Duration + TimeSpan.FromSeconds(1), Cancellation);
        Assert.Equal(0m, game.Current.Player.Money);
    }

    [Fact]
    public async Task KillAllAndSuspend_CancelEveryProcessAndWaitForCleanup()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/wait.cs",
            """
            nb.Print($"ready:{args[0]}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        var first = await runtime.StartAsync("home", "scripts/wait.cs", ["one"], 1, Cancellation);
        var second = await runtime.StartAsync("home", "scripts/wait.cs", ["two"], 1, Cancellation);
        Assert.True(first.Succeeded && second.Succeeded);
        await notifications.WaitForOutputAsync("ready:one", Cancellation);
        await notifications.WaitForOutputAsync("ready:two", Cancellation);

        Assert.Equal(2, await runtime.KillAllAsync(Cancellation));
        await notifications.WaitForAsync<ScriptCanceledNotification>(item => item.Pid == first.Pid, Cancellation);
        await notifications.WaitForAsync<ScriptCanceledNotification>(item => item.Pid == second.Pid, Cancellation);
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));

        var third = await runtime.StartAsync("home", "scripts/wait.cs", ["three"], 1, Cancellation);
        Assert.True(third.Succeeded);
        await notifications.WaitForOutputAsync("ready:three", Cancellation);

        await runtime.SuspendAsync(Cancellation);

        Assert.Equal(0d, runtime.GetUsedRam("home"));
        Assert.Empty(runtime.ProcessesRunning("home"));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        await notifications.WaitForAsync<ScriptCanceledNotification>(item => item.Pid == third.Pid, Cancellation);
    }

    [Fact]
    public async Task Prestige_CancelsRunningScriptsAndClearsScriptState()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/prestige.cs",
            """
            nb.Print("up");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            nb.Print("down");
            """,
            Cancellation);
        var started = await runtime.StartAsync("home", "scripts/prestige.cs", [], 1, Cancellation);
        Assert.True(started.Succeeded, started.FailureMessage);
        await notifications.WaitForOutputAsync("up", Cancellation);
        await ScriptTestHelpers.WaitForScriptOperationAsync(game, started.Pid, Cancellation);
        Assert.True(await SendAsync(
            game,
            new JoinFactionCommand("test-lab"),
            Cancellation));
        await ScriptTestHelpers.EarnMoneyAsync(game, 2_000m, Cancellation);
        Assert.True(await SendAsync(
            game,
            new PurchaseAugmentationCommand("synaptic-bridge"),
            Cancellation));

        Assert.True(await SendAsync(
            game,
            new InstallAugmentationsCommand(),
            Cancellation));

        await notifications.WaitForAsync<ScriptCanceledNotification>(
            item => item.Pid == started.Pid,
            Cancellation);
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
        Assert.Empty(await game.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation));
        Assert.DoesNotContain("down", notifications.OutputLines);
    }

    [Fact]
    public async Task Prestige_DeferredCompletion_DoesNotCancelScriptsStartedAfterReset()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var delayed = new SelectiveEventGame(game, static gameEvent => gameEvent is PrestigeCompleted);
        using var runtime = new ScriptRuntime(delayed);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            delayed,
            TestSetup.HomeId,
            "scripts/new-prestige.cs",
            """
            nb.Print("new-up");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        Assert.True((await delayed.SendAsync(
            new JoinFactionCommand("test-lab"),
            Actor.Terminal,
            Cancellation)).IsSuccess);
        await ScriptTestHelpers.EarnMoneyAsync(delayed, 2_000m, Cancellation);
        Assert.True((await delayed.SendAsync(
            new PurchaseAugmentationCommand("synaptic-bridge"),
            Actor.Terminal,
            Cancellation)).IsSuccess);
        Assert.True((await delayed.SendAsync(
            new InstallAugmentationsCommand(),
            Actor.Terminal,
            Cancellation)).IsSuccess);

        var newStart = await runtime.StartAsync("home", "scripts/new-prestige.cs", [], 1, Cancellation);

        Assert.True(newStart.Succeeded, newStart.FailureMessage);
        await notifications.WaitForOutputAsync("new-up", Cancellation);

        delayed.ReleaseDeferred();

        Assert.Contains(runtime.ProcessesRunning("home"), process => process.Pid == newStart.Pid);
        Assert.DoesNotContain(
            notifications.All.OfType<ScriptCanceledNotification>(),
            item => item.Filename == "scripts/new-prestige.cs");
        var active = await delayed.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation);
        Assert.Single(active, process => process.Pid == newStart.Pid);
        await runtime.SuspendAsync(Cancellation);
    }

    [Fact]
    public async Task SuspendedKillEvent_DoesNotCancelNewProcessAfterSessionReplace()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var delayed = new SelectiveEventGame(game, static gameEvent => gameEvent is ScriptKillRequested);
        using var session = new GameSession(delayed);
        using var runtime = new ScriptRuntime(session);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            delayed,
            TestSetup.HomeId,
            "scripts/old-kill.cs",
            "await nb.SleepAsync(TimeSpan.FromMinutes(1));",
            Cancellation);
        var oldStart = await runtime.StartAsync("home", "scripts/old-kill.cs", [], 1, Cancellation);
        Assert.True(oldStart.Succeeded, oldStart.FailureMessage);
        Assert.Equal(1, oldStart.Pid);
        var killed = await session.SendAsync(
            new KillScriptProcessCommand(oldStart.Pid),
            Actor.Terminal,
            Cancellation);
        Assert.True(killed.IsSuccess && killed.Value);
        await runtime.SuspendAsync(Cancellation);

        delayed.ReleaseDeferred();

        using var nextGame = TestRuntime.Create(time);
        using var nextDelayed = new SelectiveEventGame(nextGame);
        session.Replace(nextDelayed);
        await ScriptTestHelpers.WriteFileAsync(
            nextDelayed,
            TestSetup.HomeId,
            "scripts/new-kill.cs",
            """
            nb.Print("new-up");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        var newStart = await runtime.StartAsync("home", "scripts/new-kill.cs", [], 1, Cancellation);

        Assert.True(newStart.Succeeded, newStart.FailureMessage);
        Assert.Equal(1, newStart.Pid);
        await notifications.WaitForOutputAsync("new-up", Cancellation);
        Assert.DoesNotContain(
            notifications.All.OfType<ScriptCanceledNotification>(),
            item => item.Filename == "scripts/new-kill.cs");
        var active = await nextDelayed.QueryAsync(new GetScriptProcessesQuery(TestSetup.HomeId), Cancellation);
        Assert.Single(active, process => process.Pid == newStart.Pid);
        await runtime.SuspendAsync(Cancellation);
    }

    [Fact]
    public async Task MeasureRamAsync_ReportsFileAndIncludeCostsAndDiagnostics()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        await ScriptTestHelpers.ScanAsync(game, Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "lib.cx",
            """public static class Lib { public static string Value => "from-lib"; }""",
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/main.cs",
            """
            #include "lib.cx"
            nb.Print(Lib.Value);
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/bad.cs",
            """
            #include "missing.cx"
            nb.Print("x");
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/hello.cs",
            """
            #include "lib.cx"
            nb.Print(Lib.Value);
            """,
            Cancellation);

        var measured = await runtime.MeasureRamAsync("home", "scripts/main.cs", Cancellation);
        var missing = await runtime.MeasureRamAsync("home", "scripts/bad.cs", Cancellation);
        var buffer = await runtime.MeasureRamAsync(
            "home",
            "deleted.cs",
            "var value = 42;",
            Cancellation);

        Assert.True(measured.Succeeded, measured.FailureMessage);
        Assert.Equal(1.6 + 0.1, measured.RamCost, precision: 6);
        Assert.Contains(measured.Breakdown, component => component.Label == "Print()" && component.CostGb == 0.1);
        Assert.False(missing.Succeeded);
        Assert.Contains(missing.Diagnostics, diagnostic => diagnostic.Id == "NB1001");
        Assert.True(buffer.Succeeded, buffer.FailureMessage);
        Assert.Equal(1.6, buffer.RamCost, precision: 6);

        var notifications = new ScriptNotificationCollector(runtime);
        using (notifications)
        {
            var started = await runtime.StartAsync("home", "scripts/hello.cs", [], 1, Cancellation);
            Assert.True(started.Succeeded, started.FailureMessage);
            await notifications.WaitForOutputAsync("from-lib", Cancellation);
        }
    }

    [Fact]
    public async Task BeginRestart_AttemptsRecordsWithFreePidsAndSkipsFailures()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/restored.cs",
            """
            nb.Print($"restored:{nb.Storage["target"]}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        var storageId = Guid.NewGuid();
        var valid = new PersistedScriptProcess(TestSetup.HomeId, "scripts/restored.cs", [], 1)
        {
            StorageId = storageId,
            Storage = ImmutableDictionary<string, PersistedScriptValue>.Empty
                .Add("target", new PersistedScriptValue.TextValue("n00dles"))
        };
        var missing = new PersistedScriptProcess(TestSetup.HomeId, "scripts/missing.cs", [], 1);
        var unknownHost = new PersistedScriptProcess(TestSetup.MissingId, "scripts/restored.cs", [], 1);

        runtime.BeginRestart([missing, valid, unknownHost]);

        var outcomes = new List<ScriptRestartOutcome>();
        for (var index = 0; index < 3; index++)
        {
            var notification = await notifications.WaitForAsync<ScriptRestartAttemptedNotification>(
                item => !outcomes.Contains(item.Outcome),
                Cancellation);
            outcomes.Add(notification.Outcome);
        }

        Assert.Equal(3, outcomes.Count);
        Assert.False(outcomes[0].Result.Succeeded);
        Assert.Contains("not found", outcomes[0].Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.True(outcomes[1].Result.Succeeded, outcomes[1].Result.FailureMessage);
        Assert.Equal("home", outcomes[1].Hostname);
        Assert.Contains("Restarted scripts/restored.cs on home", outcomes[1].Describe());
        Assert.False(outcomes[2].Result.Succeeded);
        Assert.Null(outcomes[2].Hostname);
        Assert.Contains("no longer exists", outcomes[2].Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        await notifications.WaitForOutputAsync("restored:n00dles", Cancellation);
        var renamed = await notifications.WaitForAsync<ScriptStartedNotification>(
            item => item.Pid == outcomes[1].Result.Pid,
            Cancellation);
        Assert.Equal("home", renamed.Hostname);
        var storage = await game.QueryAsync(
            new GetScriptStorageQuery(
                outcomes[1].Result.Pid,
                ScriptActors.ForProcess(outcomes[1].Result.Pid)),
            Cancellation);
        Assert.NotNull(storage);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), storage["target"]);
    }

    [Fact]
    public async Task RestartPendingAsync_RestoredSnapshot_ClaimsOnceRestoresStorageAndRuns()
    {
        var time = new FakeTimeProvider();
        using var original = TestRuntime.Create(time);
        using var originalRuntime = new ScriptRuntime(original);
        using var originalNotifications = new ScriptNotificationCollector(originalRuntime);
        await ScriptTestHelpers.WriteFileAsync(
            original,
            TestSetup.HomeId,
            "scripts/persist.cs",
            """
            if (!nb.Storage.ContainsKey("target"))
                nb.Storage["target"] = "n00dles";
            nb.Print($"target:{nb.Storage["target"]}");
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);
        var started = await originalRuntime.StartAsync("home", "scripts/persist.cs", ["arg"], 2, Cancellation);
        Assert.True(started.Succeeded, started.FailureMessage);
        await originalNotifications.WaitForOutputAsync("target:n00dles", Cancellation);
        var snapshot = await original.QueryAsync(new GetSaveSnapshotQuery(), Cancellation);
        var saved = Assert.Single(snapshot.Scripts);
        Assert.Equal("scripts/persist.cs", saved.Filename);
        Assert.Equal(2, saved.Threads);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), saved.Storage["target"]);
        await originalRuntime.SuspendAsync(Cancellation);

        var restoredSetup = TestSetup.Starter with { RandomSeed = 0, Mode = GameMode.Freeplay };
        using var restored = new GameRuntime(
            restoredSetup,
            TestRuntime.Options,
            snapshot,
            time,
            TaskPoolScheduler.Default);
        using var restoredRuntime = new ScriptRuntime(restored);
        using var notifications = new ScriptNotificationCollector(restoredRuntime);
        var pending = await restored.QueryAsync(new GetPendingScriptRestartsQuery(), Cancellation);
        Assert.Single(pending);

        await restoredRuntime.RestartPendingAsync(Cancellation);
        var attempt = await notifications.WaitForAsync<ScriptRestartAttemptedNotification>(
            item => item.Outcome.Process.Filename == "scripts/persist.cs",
            Cancellation);
        Assert.True(attempt.Outcome.Result.Succeeded, attempt.Outcome.Result.FailureMessage);
        Assert.Equal("home", attempt.Outcome.Hostname);
        Assert.Empty(await restored.QueryAsync(new GetPendingScriptRestartsQuery(), Cancellation));

        var process = await restored.QueryAsync(
            new GetScriptProcessQuery(attempt.Outcome.Result.Pid),
            Cancellation);
        Assert.NotNull(process);
        Assert.Equal(["arg"], process.Args);
        Assert.Equal(2, process.Threads);
        var storage = await restored.QueryAsync(
            new GetScriptStorageQuery(process.Pid, ScriptActors.ForProcess(process.Pid)),
            Cancellation);
        Assert.NotNull(storage);
        Assert.Equal(new PersistedScriptValue.TextValue("n00dles"), storage["target"]);
        await notifications.WaitForOutputAsync("target:n00dles", Cancellation);

        await restoredRuntime.RestartPendingAsync(Cancellation);
        Assert.Single(notifications.All.OfType<ScriptRestartAttemptedNotification>());
        await restoredRuntime.SuspendAsync(Cancellation);
    }

    [Fact]
    public async Task RestartPendingAsync_FailedRecords_ReportNoticesAndSkipWithoutBlockingOthers()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/good.cs",
            """
            nb.Print("good-script");
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/bad.cs",
            "var broken = ;",
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/heavy.cs",
            "var value = 1;",
            Cancellation);
        var records = new[]
        {
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/missing.cs", [], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/bad.cs", [], 1),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/heavy.cs", [], 10),
            new PersistedScriptProcess(TestSetup.HomeId, "scripts/good.cs", [], 1)
        };
        var queued = await game.SendAsync(
            new QueuePendingScriptRestartsCommand([.. records]),
            Actor.System,
            Cancellation);
        Assert.True(queued.IsSuccess, queued.Message);

        await runtime.RestartPendingAsync(Cancellation);
        await notifications.WaitForCountAsync<ScriptRestartAttemptedNotification>(4, Cancellation);
        var outcomes = notifications.All
            .OfType<ScriptRestartAttemptedNotification>()
            .Select(item => item.Outcome)
            .ToArray();

        Assert.Equal(4, outcomes.Length);
        Assert.False(outcomes[0].Result.Succeeded);
        Assert.Contains("not found", outcomes[0].Result.FailureMessage, StringComparison.OrdinalIgnoreCase);
        Assert.False(outcomes[1].Result.Succeeded);
        Assert.NotEmpty(outcomes[1].Result.Diagnostics);
        Assert.False(outcomes[2].Result.Succeeded);
        Assert.Equal("script-ram-exceeded", outcomes[2].Result.RejectionCode);
        Assert.True(outcomes[3].Result.Succeeded, outcomes[3].Result.FailureMessage);
        await notifications.WaitForOutputAsync("good-script", Cancellation);
        await runtime.SuspendAsync(Cancellation);
    }

    [Fact]
    public async Task FileStorage_NormalizesClonesAndIsProcessLocal()
    {
        using var game = TestRuntime.Create(new FakeTimeProvider());
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/storage.cs",
            """
            nb.Storage["target"] = args.Length > 0 ? args[0] : "default";
            nb.Storage["count"] = 41;
            nb.Storage["big"] = 5000000000L;
            nb.Storage["ratio"] = 2.5m;
            nb.Storage["items"] = new List<object?> { "a", 1, true, null };
            nb.Storage["map"] = new Dictionary<string, object?> { ["flag"] = true };
            nb.Print($"read:{nb.Storage["target"]}:{(int)nb.Storage["count"]}:{(long)nb.Storage["big"]}");
            var items = (List<object?>)nb.Storage["items"]!;
            items.Add("mutated");
            nb.Print($"items:{((List<object?>)nb.Storage["items"]!).Count}");
            try { _ = nb.Storage["missing"]; } catch (KeyNotFoundException) { nb.Print("missing"); }
            try { nb.Storage["bad"] = new DateTime(2026, 1, 1); }
            catch (ScriptApiException exception) { nb.Print($"bad:{exception.Code}"); }
            try { nb.Storage[""] = 1; }
            catch (ScriptApiException exception) { nb.Print($"key:{exception.Code}"); }
            await nb.SleepAsync(TimeSpan.FromMinutes(1));
            """,
            Cancellation);

        var first = await runtime.StartAsync("home", "scripts/storage.cs", ["first"], 1, Cancellation);
        var second = await runtime.StartAsync("home", "scripts/storage.cs", ["second"], 1, Cancellation);

        Assert.True(first.Succeeded && second.Succeeded);
        await notifications.WaitForOutputAsync("read:first:41:5000000000", Cancellation);
        await notifications.WaitForOutputAsync("read:second:41:5000000000", Cancellation);
        await notifications.WaitForOutputAsync("items:4", Cancellation);
        await notifications.WaitForOutputAsync("missing", Cancellation);
        await notifications.WaitForOutputAsync("bad:invalid-storage-value", Cancellation);
        await notifications.WaitForOutputAsync("key:invalid-storage-key", Cancellation);
        var firstStorage = await game.QueryAsync(
            new GetScriptStorageQuery(first.Pid, ScriptActors.ForProcess(first.Pid)),
            Cancellation);
        var secondStorage = await game.QueryAsync(
            new GetScriptStorageQuery(second.Pid, ScriptActors.ForProcess(second.Pid)),
            Cancellation);
        Assert.NotNull(firstStorage);
        Assert.NotNull(secondStorage);
        Assert.Equal(new PersistedScriptValue.TextValue("first"), firstStorage["target"]);
        Assert.Equal(new PersistedScriptValue.TextValue("second"), secondStorage["target"]);
        Assert.Equal(new PersistedScriptValue.Int32Value(41), firstStorage["count"]);
        Assert.Equal(new PersistedScriptValue.Int64Value(5_000_000_000L), firstStorage["big"]);
        Assert.Equal(new PersistedScriptValue.RealValue(2.5d), firstStorage["ratio"]);
        var items = Assert.IsType<PersistedScriptValue.ListValue>(firstStorage["items"]);
        Assert.Equal(4, items.Items.Length);
        Assert.False(firstStorage.ContainsKey("bad"));
        Assert.False(firstStorage.ContainsKey(""));

        await runtime.KillAllAsync(Cancellation);
        await notifications.WaitForAsync<ScriptCanceledNotification>(item => item.Pid == first.Pid, Cancellation);
        await notifications.WaitForAsync<ScriptCanceledNotification>(item => item.Pid == second.Pid, Cancellation);
        Assert.Null(await game.QueryAsync(
            new GetScriptStorageQuery(first.Pid, ScriptActors.ForProcess(first.Pid)),
            Cancellation));
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    [Fact]
    public async Task Runtime_FailedScriptAndThrowingOutputListener_DoNotFaultOtherScripts()
    {
        var time = new FakeTimeProvider();
        using var game = TestRuntime.Create(time);
        using var runtime = new ScriptRuntime(game);
        using var notifications = new ScriptNotificationCollector(runtime);
        using var throwingListener = runtime.Notifications.Subscribe(
            _ => throw new InvalidOperationException("listener failure"));
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/fail.cs",
            """
            nb.Print("before-fail");
            throw new InvalidOperationException("boom");
            """,
            Cancellation);
        await ScriptTestHelpers.WriteFileAsync(
            game,
            TestSetup.HomeId,
            "scripts/output.cs",
            """
            nb.Print("one");
            await nb.SleepAsync(TimeSpan.FromMilliseconds(50));
            nb.Print("two");
            """,
            Cancellation);

        var failed = await runtime.StartAsync("home", "scripts/fail.cs", [], 1, Cancellation);
        var output = await runtime.StartAsync("home", "scripts/output.cs", [], 1, Cancellation);

        Assert.True(failed.Succeeded, failed.FailureMessage);
        Assert.True(output.Succeeded, output.FailureMessage);
        var failure = await notifications.WaitForAsync<ScriptFailedNotification>(
            item => item.Pid == failed.Pid,
            Cancellation);
        Assert.Contains("boom", failure.Error, StringComparison.Ordinal);
        await notifications.WaitForOutputAsync("before-fail", Cancellation);
        await notifications.WaitForOutputAsync("one", Cancellation);
        await ScriptTestHelpers.WaitForScriptOperationAsync(game, output.Pid, Cancellation);
        await ScriptTestHelpers.AdvanceAsync(game, time, TimeSpan.FromMilliseconds(100), Cancellation);
        await notifications.WaitForOutputAsync("two", Cancellation);
        await ScriptTestHelpers.WaitUntilAsync(
            () => runtime.ProcessesRunning("home").Count == 0 && runtime.GetUsedRam("home") == 0d,
            Cancellation,
            "script cleanup");
        Assert.Equal(0d, await game.QueryAsync(new GetServerUsedRamQuery(TestSetup.HomeId), Cancellation));
    }

    private static async Task<bool> SendAsync<TResult>(IGame game, ICommand<TResult> command, CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(command, Actor.Terminal, cancellationToken);
        Assert.True(result.IsSuccess, result.Message);
        return result.IsSuccess;
    }
}
