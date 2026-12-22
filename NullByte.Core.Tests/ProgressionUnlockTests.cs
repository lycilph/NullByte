using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Reactive.Concurrency;

namespace NullByte.Core.Tests;

public sealed class ProgressionUnlockTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    [Fact]
    public void UnlockIds_RemoteConnect_HasStableId()
    {
        Assert.Equal("unlocks.remote-connect", UnlockIds.RemoteConnect);
    }

    [Fact]
    public void UnlockIds_HardwareCommand_HasStableId()
    {
        Assert.Equal("unlocks.hardware-command", UnlockIds.HardwareCommand);
    }

    [Fact]
    public void ExecuteCommand_ApplyReadHardwareAdvertRule_GrantsPermanentUnlockAndEmitsEvents()
    {
        var engine = TestGame.CreateEngine();
        var triggering = new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath);

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.ReadHardwareAdvertId, triggering),
            Actor.System);

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(result.Value);
        var publication = engine.Commit();
        Assert.Equal([UnlockIds.HardwareCommand], publication.View.Progression.Unlocked);
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var applied = Assert.IsType<RuleApplied>(gameEvent);
                Assert.Equal(ProgressionRules.ReadHardwareAdvertId, applied.RuleId);
                Assert.Equal(ProgressionScope.Permanent, applied.Scope);
            },
            gameEvent =>
            {
                var granted = Assert.IsType<UnlockGranted>(gameEvent);
                Assert.Equal(UnlockIds.HardwareCommand, granted.UnlockId);
                Assert.Equal(ProgressionScope.Permanent, granted.Scope);
            },
            gameEvent =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(gameEvent);
                Assert.Equal(GameContent.HardwareAdvertEntryId, added.DefinitionId);
                Assert.Equal(
                    "The Kestrel-IX advert points you to a terminal hardware catalogue. You can now use <hardware>.",
                    added.Text);
                Assert.Equal(ProgressionScope.Permanent, added.Scope);
            });
    }

    [Fact]
    public void ExecuteCommand_ApplyReadHardwareAdvertRuleAgain_IsSuccessfulNoOp()
    {
        var engine = TestGame.CreateEngine();
        var triggering = new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath);
        Assert.True(engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.ReadHardwareAdvertId, triggering),
            Actor.System).IsSuccess);
        engine.Commit();

        var repeated = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.ReadHardwareAdvertId, triggering),
            Actor.System);

        Assert.True(repeated.IsSuccess);
        Assert.False(repeated.Value);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal([UnlockIds.HardwareCommand], publication.View.Progression.Unlocked);
    }

    [Fact]
    public void ExecuteCommand_ApplyFirstScanRule_GrantsPermanentUnlockAndEmitsEvents()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        var publication = engine.Commit();
        Assert.Equal([UnlockIds.RemoteConnect], publication.View.Progression.Unlocked);
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var applied = Assert.IsType<RuleApplied>(gameEvent);
                Assert.Equal(ProgressionRules.FirstScanId, applied.RuleId);
                Assert.Equal(ProgressionScope.Permanent, applied.Scope);
            },
            gameEvent =>
            {
                var granted = Assert.IsType<UnlockGranted>(gameEvent);
                Assert.Equal(UnlockIds.RemoteConnect, granted.UnlockId);
                Assert.Equal(ProgressionScope.Permanent, granted.Scope);
            },
            gameEvent =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(gameEvent);
                Assert.Equal(1, added.EntryId);
                Assert.Equal(GameContent.FirstScanEntryId, added.DefinitionId);
                Assert.Equal(
                    "You have opened the door to a wider world, you can now <connect> to other servers.",
                    added.Text);
                Assert.Equal(ProgressionScope.Permanent, added.Scope);
            });
    }

    [Fact]
    public void ExecuteCommand_ApplyFirstScanRuleAgain_IsSuccessfulNoOp()
    {
        var engine = TestGame.CreateEngine();
        Assert.True(engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System).IsSuccess);
        engine.Commit();

        var repeated = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstScanId, new ServersDiscovered(["kiosk-04"])),
            Actor.System);

        Assert.True(repeated.IsSuccess);
        Assert.False(repeated.Value);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal([UnlockIds.RemoteConnect], publication.View.Progression.Unlocked);
    }

    [Fact]
    public void ExecuteCommand_ApplyFirstScanRuleWithInitialUnlock_CompletesRuleWithoutDuplicateUnlockEvent()
    {
        var setup = GameSetup.Starter with { InitialUnlocks = [UnlockIds.RemoteConnect] };
        var engine = TestGame.CreateEngine(setup);

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.FirstScanId, new ServersDiscovered(["n00dles"])),
            Actor.System);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);
        var publication = engine.Commit();
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var applied = Assert.IsType<RuleApplied>(gameEvent);
                Assert.Equal(ProgressionRules.FirstScanId, applied.RuleId);
                Assert.Equal(ProgressionScope.Permanent, applied.Scope);
            },
            gameEvent =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(gameEvent);
                Assert.Equal(GameContent.FirstScanEntryId, added.DefinitionId);
                Assert.Equal(ProgressionScope.Permanent, added.Scope);
            });
        Assert.Equal([UnlockIds.RemoteConnect], publication.View.Progression.Unlocked);
    }

    [Fact]
    public void ProgressionState_IsUnlocked_ChecksPermanentAndRunScopesAndCapturesSorted()
    {
        var state = new ProgressionState();
        Assert.False(state.IsUnlocked(UnlockIds.RemoteConnect));

        Assert.True(state.Grant(ProgressionScope.Run, "unlocks.z"));
        Assert.True(state.Grant(ProgressionScope.Permanent, "unlocks.a"));
        Assert.False(state.Grant(ProgressionScope.Run, "unlocks.z"));

        Assert.True(state.IsUnlocked("unlocks.a"));
        Assert.True(state.IsUnlocked("unlocks.z"));
        Assert.False(state.IsUnlocked("unlocks.missing"));
        Assert.Equal(["unlocks.a", "unlocks.z"], state.EffectiveUnlocks);
        var snapshot = state.Capture();
        Assert.Equal(["unlocks.a"], snapshot.PermanentUnlocks);
        Assert.Equal(["unlocks.z"], snapshot.RunUnlocks);
    }

    [Fact]
    public void GameSetup_InitialUnlocksWithBlankOrDuplicateIds_Throws()
    {
        var blank = GameSetup.Starter with { InitialUnlocks = [" "] };
        var duplicate = GameSetup.Starter with { InitialUnlocks = [UnlockIds.RemoteConnect, UnlockIds.RemoteConnect] };

        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(blank));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(duplicate));
    }

    [Fact]
    public void ConnectCommand_BeforeUnlock_IsRejectedWithoutMutationOrEvent()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("unlock-required", result.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Progression.Unlocked);
        Assert.Equal("home", publication.View.Player.CurrentServer);
    }

    [Fact]
    public void ConnectCommand_BlankHostnameBeforeUnlock_IsRejectedAsInvalidTarget()
    {
        var engine = TestGame.CreateEngine();

        var result = engine.ExecuteCommand(new ConnectCommand(""), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("invalid-target", result.RejectionCode);
    }

    [Fact]
    public void ConnectCommand_AfterUnlock_ReachesExistingValidationAndConnects()
    {
        var engine = TestGame.CreateEngine(
            GameSetup.Starter with { InitialUnlocks = [UnlockIds.RemoteConnect] });

        var undiscovered = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);
        engine.ExecuteCommand(new ScanCommand(), Actor.Terminal);
        engine.Commit();
        var connected = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Terminal);

        Assert.False(undiscovered.IsSuccess);
        Assert.Equal("server-not-discovered", undiscovered.RejectionCode);
        Assert.True(connected.IsSuccess);
        Assert.Equal("n00dles", connected.Value);
    }

    [Fact]
    public async Task GameRuntime_ReadingHardwareAdvertWithRuleService_GrantsHardwareCommandUnlockOffLoop()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            GameSetup.Starter with
            {
                RandomSeed = 0,
                InitialUnlocks = [UnlockIds.RemoteConnect]
            },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        using var rules = new ProgressionRuleService(runtime);
        var unlocked = new TaskCompletionSource<(UnlockGranted Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is UnlockGranted granted)
                unlocked.TrySetResult((granted, Environment.CurrentManagedThreadId));
        });

        var scan = await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        var connected = await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        var read = await runtime.SendAsync(
            new ReadFileCommand(GameContent.HardwareAdvertPath),
            Actor.Terminal,
            TestCancellation);

        Assert.True(scan.IsSuccess);
        Assert.True(connected.IsSuccess);
        Assert.True(read.IsSuccess, read.Message);
        var (unlockEvent, threadId) = await unlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.NotEqual(runtime.LoopThreadId, threadId);
        Assert.Equal(UnlockIds.HardwareCommand, unlockEvent.UnlockId);
        Assert.Equal(ProgressionScope.Permanent, unlockEvent.Scope);
        Assert.Contains(UnlockIds.HardwareCommand, runtime.Current.Progression.Unlocked);
        Assert.Contains(
            runtime.Current.Narrative.Entries,
            entry => entry.DefinitionId == GameContent.HardwareAdvertEntryId);
    }

    [Fact]
    public async Task GameRuntime_FirstScanWithRuleService_GrantsUnlockOffLoopAndAllowsConnect()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            GameSetup.Starter with { RandomSeed = 0 },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        using var rules = new ProgressionRuleService(runtime);
        var unlocked = new TaskCompletionSource<(UnlockGranted Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is UnlockGranted granted)
                unlocked.TrySetResult((granted, Environment.CurrentManagedThreadId));
        });

        var lockedConnect = await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        var scan = await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        Assert.False(lockedConnect.IsSuccess);
        Assert.Equal("unlock-required", lockedConnect.RejectionCode);
        Assert.True(scan.IsSuccess);

        var (unlockEvent, threadId) = await unlocked.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.NotEqual(runtime.LoopThreadId, threadId);
        Assert.Equal(UnlockIds.RemoteConnect, unlockEvent.UnlockId);
        Assert.Equal(ProgressionScope.Permanent, unlockEvent.Scope);
        Assert.Contains(UnlockIds.RemoteConnect, runtime.Current.Progression.Unlocked);
        var connected = await runtime.SendAsync(new ConnectCommand("n00dles"), Actor.Terminal, TestCancellation);
        Assert.True(connected.IsSuccess);
    }
}
