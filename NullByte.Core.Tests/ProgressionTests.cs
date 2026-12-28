using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class ProgressionTests
{
    [Fact]
    public void CapabilityGate_MapsCommandsToLegacyUnlockIds()
    {
        Assert.Equal(UnlockIds.PlayerInspect, CapabilityGate.RequiredUnlock(new RecordStatusInspectedCommand()));
        Assert.Equal(UnlockIds.NetworkScan, CapabilityGate.RequiredUnlock(new ScanCommand()));
        Assert.Equal(UnlockIds.NetworkAnalyze, CapabilityGate.RequiredUnlock(new AnalyzeCommand()));
        Assert.Equal(UnlockIds.NetworkConnect, CapabilityGate.RequiredUnlock(new ConnectCommand("home")));
        Assert.Equal(UnlockIds.NetworkConnect, CapabilityGate.RequiredUnlock(new HomeCommand()));
        Assert.Equal(UnlockIds.ServerRootAccess, CapabilityGate.RequiredUnlock(new NukeCommand()));
        Assert.Equal(UnlockIds.ServerRootAccess, CapabilityGate.RequiredUnlock(new OpenServerPortCommand(ServerPort.Ssh)));
        Assert.Equal(UnlockIds.ServerBackdoor, CapabilityGate.RequiredUnlock(new BackdoorCommand()));
        Assert.Equal(UnlockIds.ServerOperations, CapabilityGate.RequiredUnlock(new HackCommand()));
        Assert.Equal(UnlockIds.ServerOperations, CapabilityGate.RequiredUnlock(new GrowCommand()));
        Assert.Equal(UnlockIds.ServerOperations, CapabilityGate.RequiredUnlock(new WeakenCommand()));
        Assert.Equal(UnlockIds.HostControls, CapabilityGate.RequiredUnlock(new PurchaseProgramCommand("nuke")));
        Assert.Equal(UnlockIds.FilesNavigation, CapabilityGate.RequiredUnlock(new ChangeDirectoryCommand("notes")));
        Assert.Equal(UnlockIds.FilesRead, CapabilityGate.RequiredUnlock(new ReadFileCommand("readme.txt")));
        Assert.Equal(UnlockIds.FilesManage, CapabilityGate.RequiredUnlock(new WriteFileCommand("a.txt", "a")));
        Assert.Equal(UnlockIds.FilesManage, CapabilityGate.RequiredUnlock(new MakeDirectoryCommand("dir")));
        Assert.Equal(UnlockIds.FilesManage, CapabilityGate.RequiredUnlock(new DeletePathCommand("a.txt")));
        Assert.Equal(
            UnlockIds.FilesManage,
            CapabilityGate.RequiredUnlock(new WriteServerFileCommand(TestSetup.HomeId, "a.txt", "a")));
        Assert.Equal(
            UnlockIds.FilesManage,
            CapabilityGate.RequiredUnlock(new DeleteServerFileCommand(TestSetup.HomeId, "a.txt")));
        Assert.Equal(
            UnlockIds.FilesManage,
            CapabilityGate.RequiredUnlock(new MoveServerFileCommand(TestSetup.HomeId, "a.txt", "b.txt")));
        Assert.Equal(
            UnlockIds.FilesManage,
            CapabilityGate.RequiredUnlock(new CopyServerFilesCommand(TestSetup.HomeId, TestSetup.N00dlesId, ["a.txt"])));
        Assert.Null(CapabilityGate.RequiredUnlock(new SleepCommand(TimeSpan.FromSeconds(1))));
        Assert.Equal(UnlockIds.ActivitiesLearn, CapabilityGate.RequiredUnlock(new StartStudyCommand("algorithms")));
        Assert.Equal(UnlockIds.ActivitiesLearn, CapabilityGate.RequiredUnlock(new StartTrainingCommand("strength")));
        Assert.Equal(UnlockIds.ActivitiesCrime, CapabilityGate.RequiredUnlock(new StartCrimeCommand("mug")));
        Assert.Equal(UnlockIds.ActivitiesWork, CapabilityGate.RequiredUnlock(new ApplyForCompanyCommand("pixelworks")));
        Assert.Equal(UnlockIds.ActivitiesWork, CapabilityGate.RequiredUnlock(new StartCompanyWorkCommand("pixelworks")));
        Assert.Equal(UnlockIds.ActivitiesManage, CapabilityGate.RequiredUnlock(new StopActivityCommand()));
        Assert.Equal(UnlockIds.ActivitiesManage, CapabilityGate.RequiredUnlock(new SetActivityModeCommand(ActivityMode.Background)));
        Assert.Equal(UnlockIds.FactionsManage, CapabilityGate.RequiredUnlock(new JoinFactionCommand("ghostline")));
        Assert.Equal(UnlockIds.FactionsManage, CapabilityGate.RequiredUnlock(new StartFactionWorkCommand("ghostline")));
        Assert.Equal(UnlockIds.AugmentationsPurchase, CapabilityGate.RequiredUnlock(new PurchaseAugmentationCommand("x")));
        Assert.Equal(UnlockIds.PrestigeInstall, CapabilityGate.RequiredUnlock(new InstallAugmentationsCommand()));
        Assert.Equal(UnlockIds.BotnetPurchase, CapabilityGate.RequiredUnlock(new PurchaseBotnetNodeCommand()));
        Assert.Equal(UnlockIds.BotnetUpgrade, CapabilityGate.RequiredUnlock(new UpgradeBotnetNodeCommand(0, BotnetUpgradeKind.Level)));
        Assert.Equal(UnlockIds.CloudPurchase, CapabilityGate.RequiredUnlock(new PurchaseCloudServerCommand("cloud", 8)));
        Assert.Equal(UnlockIds.CloudManage, CapabilityGate.RequiredUnlock(new UpgradeCloudServerCommand(default)));
        Assert.Equal(UnlockIds.CloudManage, CapabilityGate.RequiredUnlock(new RenameCloudServerCommand(default, "new")));
        Assert.Equal(UnlockIds.SystemDialog, CapabilityGate.RequiredUnlock(new CompleteDialogueEntryCommand("topic")));
        Assert.Equal(UnlockIds.HardwareCommand, CapabilityGate.RequiredUnlock(new PurchaseHardwareCommand("kestrel-ix")));
        Assert.Null(CapabilityGate.RequiredUnlock(new RecordScriptStartedCommand("home", "a.cs")));
    }

    [Fact]
    public void CapabilityGate_GatesScriptAndIntegrationActorsButNotSystem()
    {
        var setup = TestSetup.Starter with { Mode = GameMode.Tutorial };
        var engine = TestGame.CreateEngine(setup);

        var script = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Script("script-1"));
        var integration = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.Integration("integration"));
        var system = engine.ExecuteCommand(new ConnectCommand("n00dles"), Actor.System);

        Assert.Equal("unlock-required", script.RejectionCode);
        Assert.Equal("unlock-required", integration.RejectionCode);
        Assert.Equal("server-not-discovered", system.RejectionCode);
    }

    [Fact]
    public void Freeplay_ProgramPurchase_DoesNotEmitDuplicateUnlockGranted()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        Assert.True(engine.ExecuteCommand(new EarnMoneyCommand(1_000m), Actor.Terminal).IsSuccess);
        engine.Commit();

        var purchase = engine.ExecuteCommand(
            new PurchaseProgramCommand(GameContent.BruteSshProgramId),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(purchase.IsSuccess, purchase.Message);
        Assert.Contains(publication.Events, gameEvent => gameEvent is ProgramPurchased);
        Assert.DoesNotContain(publication.Events, gameEvent => gameEvent is UnlockGranted);
        Assert.Contains(UnlockIds.PortSsh, publication.View.Unlocks.Unlocked);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Contains(UnlockIds.PortSsh, snapshot.Chronicle.PermanentUnlocks);
        Assert.Contains(UnlockIds.PortSsh, snapshot.Chronicle.RunUnlocks);
    }

    [Fact]
    public void JournalGuideQuery_FiltersByEffectiveUnlocksAndFreeplayReturnsAll()
    {
        var tutorial = TestSetup.Starter with { Mode = GameMode.Tutorial };
        var engine = TestGame.CreateEngine(tutorial);
        engine.Commit();

        var initial = engine.ExecuteQuery(new GetJournalGuideQuery());
        Assert.Equal(["journal.status"], initial.Entries.Select(entry => entry.Id));

        Assert.True(engine.ExecuteCommand(
            new ApplyRuleCommand(NarrativeMilestoneIds.StatusUsed, new StatusInspected()),
            Actor.System).IsSuccess);
        engine.Commit();
        var afterStatus = engine.ExecuteQuery(new GetJournalGuideQuery());
        Assert.Equal(["journal.status", "journal.host"], afterStatus.Entries.Select(entry => entry.Id));

        var freeplay = TestGame.CreateEngine();
        freeplay.Commit();
        var all = freeplay.ExecuteQuery(new GetJournalGuideQuery());
        Assert.Equal(["journal.status", "journal.host", "journal.hardware"], all.Entries.Select(entry => entry.Id));
    }

    [Theory]
    [InlineData(GameMode.Tutorial)]
    [InlineData(GameMode.Freeplay)]
    public void Prestige_PreservesModeAndPermanentDialogueStateAndResetsRunScopedState(GameMode mode)
    {
        var setup = TestSetup.Starter with
        {
            Mode = mode,
            RandomSeed = 42,
            InitialUnlocks = [UnlockIds.SystemDialog],
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        engine.Commit();
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("topic.what-am-i", []),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        Assert.True(engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        if (mode == GameMode.Tutorial)
        {
            Assert.Contains(
                engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
                entry => entry.Id == "scene.baseline" && entry.IsPending);
        }
        ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.System);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.System);
        ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Focused),
            Actor.System);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.System);
        var install = ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.System);
        var publication = engine.Commit();

        Assert.Equal([GameContent.TestAugmentationId], install.Installed);
        Assert.Equal(mode, publication.View.Mode);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(mode, snapshot.Mode);
        Assert.Empty(snapshot.Chronicle.QueuedDialogueScenes);
        Assert.Contains("topic.what-am-i", snapshot.Chronicle.CompletedDialogueEntries);
        Assert.Contains(
            snapshot.Chronicle.DialoguePaths,
            path => path.EntryId == "topic.what-am-i" && path.ReplyIds.IsEmpty);
        Assert.DoesNotContain(NarrativeMilestoneIds.ExpansionFirstScript, snapshot.Chronicle.RunCompletedRules);
        if (mode == GameMode.Tutorial)
        {
            Assert.Contains(
                publication.View.Narrative.Entries,
                entry => entry.DefinitionId == GameContent.InitializationEntryId);
            Assert.DoesNotContain(
                publication.View.Narrative.Entries,
                entry => entry.DefinitionId == EventRules.ScriptStartedEntryId);
        }
        else
        {
            Assert.Contains(
                snapshot.Chronicle.RunUnlocks,
                unlockId => string.Equals(unlockId, UnlockIds.SystemDialog, StringComparison.Ordinal));
            Assert.Contains(
                publication.View.Unlocks.Unlocked,
                unlockId => string.Equals(unlockId, UnlockIds.HardwareCommand, StringComparison.Ordinal));
        }

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.Equal(mode, restored.Commit().View.Mode);
        Assert.Equal(mode, restored.Current.Mode);
        Assert.Contains("topic.what-am-i", restored.Current.Narrative.CompletedDialogueEntries);
    }

    [Fact]
    public void Snapshot_VersionThirteen_IsRejected()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 13 }));
    }

    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }
}
