using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class ScriptProcessStateTests
{
    private static GameEngine CreateEngine(GameSetup? setup = null)
    {
        var engine = TestGame.CreateEngine(setup);
        engine.Commit();
        return engine;
    }

    private static GameEngine CreateScannedEngine(GameSetup? setup = null)
    {
        var engine = CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();
        return engine;
    }

    private static StartScriptProcessCommand StartCommand(
        string hostname = "home",
        string filename = "scripts/hello.cs",
        ImmutableArray<string> args = default,
        int threads = 1,
        double ramCost = 1.6,
        ImmutableArray<int> ancestorPids = default,
        Guid storageId = default,
        ImmutableDictionary<string, PersistedScriptValue>? storage = null) =>
        new(hostname, filename, args, threads, ramCost, ancestorPids, storageId, storage);

    [Fact]
    public void StartScriptProcessCommand_ValidLaunch_AllocatesPidReservesRamAndEmitsScriptStarted()
    {
        var engine = CreateEngine();

        var pid = TestGame.ExecuteSuccess(
            engine,
            StartCommand(
                hostname: " home ",
                filename: "/scripts/hello.cs",
                args: ["first", "second"],
                threads: 2,
                ramCost: 3.2,
                ancestorPids: [7]),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal(1, pid);
        var started = Assert.IsType<ScriptStarted>(Assert.Single(publication.Events));
        Assert.Equal(1, started.ProcessId);
        Assert.Equal("home", started.Hostname);
        Assert.Equal("scripts/hello.cs", started.Filename);
        Assert.Equal(2, started.Threads);
        Assert.Equal(3.2, started.RamCost);

        var process = Assert.Single(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Equal(pid, process.Pid);
        Assert.Equal("scripts/hello.cs", process.Filename);
        Assert.Equal(["first", "second"], process.Args);
        Assert.Equal(2, process.Threads);
        Assert.Equal(TestSetup.HomeId, process.HostServerId);
        Assert.Equal("home", process.Hostname);
        Assert.Equal(ScriptProcessState.Running, process.State);
        Assert.Equal(3.2, process.RamCost);
        Assert.Equal([7], process.AncestorPids);
        Assert.Equal(3.2, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
    }

    [Fact]
    public void StartScriptProcessCommand_PidAllocation_IsMonotonicAcrossCompletion()
    {
        var engine = CreateEngine();
        var first = TestGame.ExecuteSuccess(engine, StartCommand(), Actor.Terminal);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(first), Actor.System);
        engine.Commit();

        var second = TestGame.ExecuteSuccess(engine, StartCommand(), Actor.Terminal);

        Assert.Equal(1, first);
        Assert.Equal(2, second);
    }

    [Fact]
    public void StartScriptProcessCommand_InvalidInputs_RejectInDocumentedValidationOrder()
    {
        var engine = CreateScannedEngine();

        AssertRejected(
            engine,
            new StartScriptProcessCommand("no-such-server", "missing.cs", [null!], 0, double.NaN),
            "server-not-found");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("kiosk-04", "missing.cs", [null!], 0, double.NaN),
            "root-access-required");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "missing.cs", [null!], 0, double.NaN),
            "file-not-found");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", [null!], 0, double.NaN),
            "invalid-arguments");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["ok"], 0, double.NaN),
            "invalid-threads");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["ok"], 1, double.NaN),
            "invalid-ram-cost");
        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", ["ok"], 1, 8.1),
            "script-ram-exceeded");

        Assert.Empty(engine.Commit().Events);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(-0.1)]
    public void StartScriptProcessCommand_InvalidRamCost_RejectedWithoutProcess(double ramCost)
    {
        var engine = CreateEngine();

        AssertRejected(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", RamCost: ramCost),
            "invalid-ram-cost");

        Assert.Empty(engine.Commit().Events);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
    }

    [Fact]
    public void StartScriptProcessCommand_UndiscoveredServer_Rejected()
    {
        var engine = CreateEngine();

        AssertRejected(
            engine,
            new StartScriptProcessCommand("n00dles", "hello.cs"),
            "server-not-discovered");

        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.N00dlesId)));
    }

    [Fact]
    public void StartScriptProcessCommand_RootRequired_HostWithoutRootRejected()
    {
        var engine = CreateScannedEngine();

        AssertRejected(
            engine,
            new StartScriptProcessCommand("kiosk-04", "hello.cs"),
            "root-access-required");
    }

    [Fact]
    public void StartScriptProcessCommand_ConcurrentReservations_EnforceAvailableRamAndReservationCleanup()
    {
        var engine = CreateEngine();

        var first = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 4d), Actor.Terminal);
        var second = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 4d), Actor.Terminal);
        engine.Commit();
        Assert.Equal(8d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));

        var rejected = engine.ExecuteCommand(StartCommand(ramCost: 0.1d), Actor.Terminal);
        Assert.Equal("script-ram-exceeded", rejected.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(first), Actor.System);
        engine.Commit();
        Assert.Equal(4d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));

        var third = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 4d), Actor.Terminal);
        engine.Commit();
        Assert.Equal(3, third);
        Assert.Equal(8d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Equal([second, third], engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)).Select(p => p.Pid));
    }

    [Fact]
    public void StartScriptProcessCommand_ExactServerCapacity_Succeeds()
    {
        var engine = CreateEngine();

        var pid = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 8d), Actor.Terminal);

        Assert.Equal(1, pid);
        Assert.Equal(8d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
    }

    [Fact]
    public void KillScriptProcessCommand_HoldsRamUntilCompletionAndKillsOnlyOnce()
    {
        var engine = CreateEngine();
        var pid = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 4d), Actor.Terminal);
        engine.Commit();

        var killed = TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(pid), Actor.Terminal);
        var killPublication = engine.Commit();

        Assert.True(killed);
        var request = Assert.IsType<ScriptKillRequested>(Assert.Single(killPublication.Events));
        Assert.Equal([pid], request.Pids);
        Assert.Equal(4d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        var process = engine.ExecuteQuery(new GetScriptProcessQuery(pid));
        Assert.NotNull(process);
        Assert.Equal(ScriptProcessState.Killed, process.State);

        var secondKill = TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(pid), Actor.Terminal);
        Assert.False(secondKill);
        Assert.Empty(engine.Commit().Events);

        var completed = TestGame.ExecuteSuccess(
            engine,
            new CompleteScriptProcessCommand(pid),
            Actor.System);
        engine.Commit();

        Assert.Equal(pid, completed.Pid);
        Assert.Equal(ScriptProcessState.Killed, completed.State);
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Null(engine.ExecuteQuery(new GetScriptProcessQuery(pid)));
        Assert.False(TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(pid), Actor.Terminal));
    }

    [Fact]
    public void CompleteScriptProcessCommand_AfterCompletion_RunKillAndStorageAreCleaned()
    {
        var engine = CreateEngine();
        var pid = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 2d), Actor.Terminal);
        engine.Commit();
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "key", new PersistedScriptValue.TextValue("value")),
            ScriptActors.ForProcess(pid));

        var completed = TestGame.ExecuteSuccess(
            engine,
            new CompleteScriptProcessCommand(pid, ScriptProcessState.Failed),
            Actor.System);
        engine.Commit();

        Assert.Equal(ScriptProcessState.Failed, completed.State);
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Null(engine.ExecuteQuery(new GetScriptProcessQuery(pid)));
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(pid, ScriptActors.ForProcess(pid))));
        Assert.False(TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(pid), Actor.Terminal));
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void KillScriptProcessCommand_AfterCompletion_ReturnsFalse()
    {
        var engine = CreateEngine();
        var pid = TestGame.ExecuteSuccess(engine, StartCommand(), Actor.Terminal);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(pid), Actor.System);
        engine.Commit();

        var killed = TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(pid), Actor.Terminal);

        Assert.False(killed);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void CompleteScriptProcessCommand_InvalidStateOrMissingProcess_Rejected()
    {
        var engine = CreateEngine();
        var pid = TestGame.ExecuteSuccess(engine, StartCommand(), Actor.Terminal);
        engine.Commit();

        var invalidOutcome = engine.ExecuteCommand(
            new CompleteScriptProcessCommand(pid, ScriptProcessState.Running),
            Actor.System);
        var missing = engine.ExecuteCommand(new CompleteScriptProcessCommand(999), Actor.System);

        Assert.Equal("invalid-script-state", invalidOutcome.RejectionCode);
        Assert.Equal("script-process-not-found", missing.RejectionCode);
    }

    [Fact]
    public void KillAllScriptProcessesCommand_KillsEveryRunningProcessOnceAndKeepsReservations()
    {
        var engine = CreateScannedEngine();
        var homeOne = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 1d), Actor.Terminal);
        var homeTwo = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 1d), Actor.Terminal);
        var remote = TestGame.ExecuteSuccess(
            engine,
            StartCommand(hostname: "n00dles", filename: "hello.cs", ramCost: 2d),
            Actor.Terminal);
        engine.Commit();

        var killed = TestGame.ExecuteSuccess(engine, new KillAllScriptProcessesCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal(3, killed);
        var request = Assert.IsType<ScriptKillRequested>(Assert.Single(publication.Events));
        Assert.Equal([homeOne, homeTwo, remote], request.Pids);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.N00dlesId)));
        Assert.Equal(2d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Equal(2d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.N00dlesId)));

        Assert.Equal(0, TestGame.ExecuteSuccess(engine, new KillAllScriptProcessesCommand(), Actor.Terminal));
        Assert.Empty(engine.Commit().Events);
        TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(homeOne), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(homeTwo), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new KillScriptProcessCommand(remote), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(homeOne), Actor.System);
        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(homeTwo), Actor.System);
        TestGame.ExecuteSuccess(engine, new CompleteScriptProcessCommand(remote), Actor.System);
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.N00dlesId)));
    }

    [Fact]
    public void StartScriptProcessCommand_TutorialFirstScript_EmitsScriptStartedBeforeUnlockEffectsAndWithoutGate()
    {
        var setup = TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            InitialUnlocks = [UnlockIds.ScriptsExecute]
        };
        var engine = CreateEngine(setup);

        var pid = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 0d), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal(1, pid);
        Assert.Contains(
            publication.Events,
            gameEvent => gameEvent is ScriptStarted { ProcessId: 1, Hostname: "home", Filename: "scripts/hello.cs" });
        Assert.Contains(UnlockIds.ScriptsInspect, publication.View.Unlocks.Unlocked);
        Assert.Contains(UnlockIds.ScriptsControl, publication.View.Unlocks.Unlocked);
    }

    [Fact]
    public void StartScriptProcessCommand_TutorialWithoutCapability_Rejected()
    {
        var engine = CreateEngine(TestSetup.Starter with { Mode = GameMode.Tutorial });

        var rejected = engine.ExecuteCommand(StartCommand(ramCost: 0d), Actor.Terminal);

        Assert.Equal("unlock-required", rejected.RejectionCode);
        Assert.Empty(engine.Commit().Events);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
    }

    [Fact]
    public void RecordScriptStartedCommand_EphemeralRun_EmitsEventWithZeroPidAndNoProcessState()
    {
        var engine = CreateEngine();

        Assert.True(TestGame.ExecuteSuccess(
            engine,
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal));
        var publication = engine.Commit();

        var started = Assert.IsType<ScriptStarted>(Assert.Single(publication.Events));
        Assert.Equal(0, started.ProcessId);
        Assert.Equal("home", started.Hostname);
        Assert.Equal("scripts/hello.cs", started.Filename);
        Assert.Equal(1, started.Threads);
        Assert.Equal(0d, started.RamCost);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Equal(1, TestGame.ExecuteSuccess(engine, StartCommand(), Actor.Terminal));
    }

    [Fact]
    public void CapabilityGate_ScriptCommands_MapToLegacyUnlockIds()
    {
        Assert.Equal(
            UnlockIds.ScriptsExecute,
            CapabilityGate.RequiredUnlock(new StartScriptProcessCommand("home", "scripts/hello.cs")));
        Assert.Equal(
            UnlockIds.ScriptsControl,
            CapabilityGate.RequiredUnlock(new KillScriptProcessCommand(1)));
        Assert.Equal(
            UnlockIds.ScriptsControl,
            CapabilityGate.RequiredUnlock(new KillAllScriptProcessesCommand()));
        Assert.Null(CapabilityGate.RequiredUnlock(new CompleteScriptProcessCommand(1)));
        Assert.Null(CapabilityGate.RequiredUnlock(
            new SetScriptStorageCommand(1, "key", PersistedScriptValue.Null)));
        Assert.Null(CapabilityGate.RequiredUnlock(new RemoveScriptStorageCommand(1, "key")));
        Assert.Null(CapabilityGate.RequiredUnlock(new ClearScriptStorageCommand(1)));
        Assert.Null(CapabilityGate.RequiredUnlock(new RecordScriptStartedCommand("home", "scripts/hello.cs")));
    }

    [Fact]
    public void InstallAugmentations_Prestige_ClearsProcessStateStorageAndPendingRestarts()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    "lab",
                    "Lab",
                    "Lab.",
                    TestContent.Requirements(),
                    [],
                    [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "boost",
                    "Boost",
                    "Boost.",
                    ["lab"],
                    0m,
                    0d,
                    [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)))
            ]
        };
        var engine = CreateEngine(TestSetup.Starter with { Content = content });
        var pid = TestGame.ExecuteSuccess(engine, StartCommand(ramCost: 2d), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new SetScriptStorageCommand(pid, "key", new PersistedScriptValue.TextValue("value")),
            ScriptActors.ForProcess(pid));
        var restart = new PersistedScriptProcess(
            TestSetup.HomeId,
            "scripts/hello.cs",
            ["arg"],
            1)
        {
            StorageId = Guid.NewGuid()
        };
        TestGame.ExecuteSuccess(
            engine,
            new QueuePendingScriptRestartsCommand([restart]),
            Actor.System);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("boost"), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Contains(publication.Events, gameEvent => gameEvent is PrestigeCompleted);
        Assert.Empty(engine.ExecuteQuery(new GetScriptProcessesQuery(TestSetup.HomeId)));
        Assert.Null(engine.ExecuteQuery(new GetScriptProcessQuery(pid)));
        Assert.Equal(0d, engine.ExecuteQuery(new GetServerUsedRamQuery(TestSetup.HomeId)));
        Assert.Null(engine.ExecuteQuery(new GetScriptStorageQuery(pid, ScriptActors.ForProcess(pid))));
        Assert.Empty(engine.ExecuteQuery(new GetPendingScriptRestartsQuery()));
        Assert.Empty(TestGame.ExecuteSuccess(engine, new ClaimPendingScriptRestartsCommand(), Actor.System));
        var next = TestGame.ExecuteSuccess(
            engine,
            new StartScriptProcessCommand("home", "scripts/hello.cs", RamCost: 0d),
            Actor.System);
        Assert.Equal(pid + 1, next);
    }

    private static void AssertRejected(GameEngine engine, StartScriptProcessCommand command, string expectedCode)
    {
        var result = engine.ExecuteCommand(command, Actor.Terminal);
        Assert.False(result.IsSuccess);
        Assert.Equal(expectedCode, result.RejectionCode);
    }
}
