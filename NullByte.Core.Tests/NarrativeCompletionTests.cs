using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Reactive.Concurrency;
using System.Reactive.Linq;

namespace NullByte.Core.Tests;

public sealed class NarrativeCompletionTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static FileRead BootstrapFileRead => new(GameContent.BootstrapLogHostname, GameContent.BootstrapLogPath);

    [Fact]
    public void ExecuteCommand_ApplyBootstrapLogRuleBeforeDiscoveringServer_IsStateGatedNoOp()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
        Assert.True(publication.View.Narrative.Discoveries.IsDefaultOrEmpty);
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.DoesNotContain(UnlockIds.DialogueCommand, publication.View.Progression.Unlocked);

        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();
        var retried = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var retriedPublication = engine.Commit();

        Assert.True(retried.IsSuccess);
        Assert.True(retried.Value);
        Assert.Contains(retriedPublication.Events, gameEvent => gameEvent is DiscoveryRecorded);
    }

    [Fact]
    public void ExecuteCommand_ApplyBootstrapLogRule_RecordsDiscoveryQueuesDialogueAndGrantsUnlock()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(result.Value);
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var applied = Assert.IsType<RuleApplied>(gameEvent);
                Assert.Equal(ProgressionRules.BootstrapLogId, applied.RuleId);
                Assert.Equal(ProgressionScope.Permanent, applied.Scope);
            },
            gameEvent =>
            {
                var discovery = Assert.IsType<DiscoveryRecorded>(gameEvent);
                Assert.Equal(GameContent.BootstrapDiscoveryId, discovery.DiscoveryId);
            },
            gameEvent =>
            {
                var added = Assert.IsType<NarrativeEntryAdded>(gameEvent);
                Assert.Equal(1, added.EntryId);
                Assert.Equal(GameContent.BootstrapDiscoveryId, added.DefinitionId);
                Assert.Equal(
                    "Bootstrap log recovered from home:notes/boot.txt. An earlier initialization left a message before yours.",
                    added.Text);
                Assert.Equal(ProgressionScope.Permanent, added.Scope);
            },
            gameEvent =>
            {
                var queued = Assert.IsType<DialogueSceneQueued>(gameEvent);
                Assert.Equal(GameContent.BootstrapDialogueId, queued.EntryId);
            },
            gameEvent =>
            {
                var granted = Assert.IsType<UnlockGranted>(gameEvent);
                Assert.Equal(UnlockIds.DialogueCommand, granted.UnlockId);
                Assert.Equal(ProgressionScope.Permanent, granted.Scope);
            });

        var narrative = publication.View.Narrative;
        var entry = Assert.Single(narrative.Entries);
        Assert.Equal(GameContent.BootstrapDiscoveryId, entry.DefinitionId);
        Assert.False(entry.Seen);
        Assert.Equal([GameContent.BootstrapDiscoveryId], narrative.Discoveries);
        Assert.True(narrative.CompletedDialogueEntries.IsDefaultOrEmpty);
        var scene = Assert.Single(narrative.QueuedDialogueScenes);
        Assert.Equal(GameContent.BootstrapDialogueId, scene.EntryId);
        Assert.Equal("Earlier initialization", scene.Title);
        Assert.Equal("start", scene.NodeId);
        Assert.Equal("A recovered bootstrap fragment asks: who initialized you?", scene.Text);
        Assert.Equal(["query", "ignore"], scene.Replies.Select(reply => reply.Id));
        Assert.False(scene.CanComplete);

        Assert.Contains(UnlockIds.DialogueCommand, publication.View.Progression.Unlocked);
        var unlock = Assert.Single(
            publication.View.Progression.Unlocks,
            view => view.Id == UnlockIds.DialogueCommand);
        Assert.Equal("Dialogue channel", unlock.Name);
        Assert.True(unlock.IsUnlocked);
        Assert.False(Assert.Single(
            publication.View.Progression.Unlocks,
            view => view.Id == UnlockIds.HardwareCommand).IsUnlocked);

        var repeated = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var repeatedPublication = engine.Commit();
        Assert.True(repeated.IsSuccess);
        Assert.False(repeated.Value);
        Assert.Empty(repeatedPublication.Events);
        Assert.Single(repeatedPublication.View.Narrative.Entries);
    }

    [Fact]
    public void ExecuteCommand_ApplyBootstrapLogRuleWithMissingDiscovery_IsRejectedWithoutMutation()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Content = TestContent.Starter with { Discoveries = [] }
        };
        var engine = TestGame.CreateEngine(setup);
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("discovery-not-found", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.DoesNotContain(UnlockIds.DialogueCommand, publication.View.Progression.Unlocked);
    }

    [Fact]
    public void ExecuteCommand_ApplyBootstrapLogRuleWithMissingDialogue_IsRejectedWithoutMutation()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 0,
            Content = TestContent.Starter with { Dialogues = [] }
        };
        var engine = TestGame.CreateEngine(setup);
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("dialogue-entry-not-found", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Empty(publication.View.Narrative.Entries);
        Assert.True(publication.View.Narrative.Discoveries.IsDefaultOrEmpty);
        Assert.DoesNotContain(UnlockIds.DialogueCommand, publication.View.Progression.Unlocked);
    }

    [Fact]
    public void ChooseDialogueReplyCommand_ValidatesChoiceAdvancesSceneAndCompletes()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });
        QueueBootstrapScene(engine);

        var prematureComplete = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand(GameContent.BootstrapDialogueId),
            Actor.Terminal);
        var prematurePublication = engine.Commit();
        Assert.False(prematureComplete.IsSuccess);
        Assert.Equal("dialogue-not-complete", prematureComplete.RejectionCode);
        Assert.Empty(prematurePublication.Events);
        Assert.Single(prematurePublication.View.Narrative.QueuedDialogueScenes);

        var missingReply = engine.ExecuteCommand(
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "missing"),
            Actor.Terminal);
        Assert.False(missingReply.IsSuccess);
        Assert.Equal("dialogue-reply-not-found", missingReply.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var missingEntry = engine.ExecuteCommand(
            new ChooseDialogueReplyCommand("dialogues.missing", "query"),
            Actor.Terminal);
        Assert.False(missingEntry.IsSuccess);
        Assert.Equal("dialogue-entry-not-found", missingEntry.RejectionCode);

        var chosen = engine.ExecuteCommand(
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        var chosenPublication = engine.Commit();
        Assert.True(chosen.IsSuccess, chosen.Message);
        Assert.True(chosen.Value);
        var replyEvent = Assert.IsType<DialogueReplyChosen>(Assert.Single(chosenPublication.Events));
        Assert.Equal(GameContent.BootstrapDialogueId, replyEvent.EntryId);
        Assert.Equal("start", replyEvent.NodeId);
        Assert.Equal("query", replyEvent.ReplyId);
        Assert.Equal("query-result", replyEvent.NextNodeId);

        var advanced = Assert.Single(chosenPublication.View.Narrative.QueuedDialogueScenes);
        Assert.Equal("query-result", advanced.NodeId);
        Assert.Equal(
            "No signature is present. Only the same checksum written before your own boot.",
            advanced.Text);
        Assert.Empty(advanced.Replies);
        Assert.True(advanced.CanComplete);

        var completed = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand(GameContent.BootstrapDialogueId),
            Actor.Terminal);
        var completedPublication = engine.Commit();
        Assert.True(completed.IsSuccess, completed.Message);
        Assert.True(completed.Value);
        var completedEvent = Assert.IsType<DialogueEntryCompleted>(Assert.Single(completedPublication.Events));
        Assert.Equal(GameContent.BootstrapDialogueId, completedEvent.EntryId);
        Assert.True(completedPublication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Equal(
            [GameContent.BootstrapDialogueId],
            completedPublication.View.Narrative.CompletedDialogueEntries);

        var chooseAfterComplete = engine.ExecuteCommand(
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        var completeAgain = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand(GameContent.BootstrapDialogueId),
            Actor.Terminal);
        Assert.False(chooseAfterComplete.IsSuccess);
        Assert.Equal("dialogue-not-queued", chooseAfterComplete.RejectionCode);
        Assert.False(completeAgain.IsSuccess);
        Assert.Equal("dialogue-not-queued", completeAgain.RejectionCode);
    }

    [Fact]
    public void ChooseDialogueReplyCommand_WhenEntryExistsButIsNotQueued_IsRejected()
    {
        var engine = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });

        var result = engine.ExecuteCommand(
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("dialogue-not-queued", result.RejectionCode);
        Assert.Empty(publication.Events);
    }

    [Fact]
    public void GameSnapshot_QueuedDialogueSceneMidway_RoundTripsAndCompletesAfterRestore()
    {
        var setup = TestSetup.Starter with { RandomSeed = 0 };
        var engine = TestGame.CreateEngine(setup);
        QueueBootstrapScene(engine);
        ExecuteSuccess(
            engine,
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        engine.Commit();

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(
            [new SnapshotDialogueScene(GameContent.BootstrapDialogueId, "query-result")],
            snapshot.Progression.QueuedDialogueScenes);
        Assert.Equal(
            [new SnapshotDialogueChoice(GameContent.BootstrapDialogueId, "start", "query")],
            snapshot.Progression.DialogueChoices);
        Assert.Equal([GameContent.BootstrapDiscoveryId], snapshot.Progression.Discoveries);
        Assert.Empty(snapshot.Progression.CompletedDialogueEntries);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        var restoredNarrative = restored.Current.Narrative;
        var scene = Assert.Single(restoredNarrative.QueuedDialogueScenes);
        Assert.Equal(GameContent.BootstrapDialogueId, scene.EntryId);
        Assert.Equal("query-result", scene.NodeId);
        Assert.True(scene.CanComplete);
        Assert.Equal([GameContent.BootstrapDiscoveryId], restoredNarrative.Discoveries);
        Assert.Contains(UnlockIds.DialogueCommand, restored.Current.Progression.Unlocked);
        var restoredSnapshot = restored.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(
            snapshot.Progression.Entries.ToArray(),
            restoredSnapshot.Progression.Entries.ToArray());

        var completed = restored.ExecuteCommand(
            new CompleteDialogueEntryCommand(GameContent.BootstrapDialogueId),
            Actor.Terminal);
        var publication = restored.Commit();
        Assert.True(completed.IsSuccess, completed.Message);
        Assert.IsType<DialogueEntryCompleted>(Assert.Single(publication.Events));
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Equal(
            [GameContent.BootstrapDialogueId],
            publication.View.Narrative.CompletedDialogueEntries);
    }

    public static TheoryData<string> InvalidDialogueSnapshotCases => new()
    {
        "missing_collections",
        "empty_discovery",
        "duplicate_discovery",
        "unknown_queued_entry",
        "duplicate_queued_entry",
        "invalid_queued_node",
        "queued_and_completed",
        "unknown_completed_entry",
        "duplicate_completed_entry",
        "unknown_choice_entry",
        "unknown_choice_node",
        "unknown_choice_reply",
        "duplicate_choice"
    };

    [Theory]
    [MemberData(nameof(InvalidDialogueSnapshotCases))]
    public void GameEngine_FromSnapshot_WithInvalidNarrativeCompletionState_ThrowsArgumentException(string caseName)
    {
        var setup = TestSetup.Starter with { RandomSeed = 0 };
        var engine = TestGame.CreateEngine(setup);
        QueueBootstrapScene(engine);
        ExecuteSuccess(
            engine,
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        engine.Commit();
        var valid = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var progression = valid.Progression;
        var choice = Assert.Single(progression.DialogueChoices);
        var invalid = caseName switch
        {
            "missing_collections" => valid with
            {
                Progression = progression with { Discoveries = default }
            },
            "empty_discovery" => valid with
            {
                Progression = progression with { Discoveries = [" "] }
            },
            "duplicate_discovery" => valid with
            {
                Progression = progression with
                {
                    Discoveries = [GameContent.BootstrapDiscoveryId, GameContent.BootstrapDiscoveryId]
                }
            },
            "unknown_queued_entry" => valid with
            {
                Progression = progression with
                {
                    QueuedDialogueScenes = [new SnapshotDialogueScene("dialogues.missing", "start")]
                }
            },
            "duplicate_queued_entry" => valid with
            {
                Progression = progression with
                {
                    QueuedDialogueScenes =
                    [
                        new SnapshotDialogueScene(GameContent.BootstrapDialogueId, "start"),
                        new SnapshotDialogueScene(GameContent.BootstrapDialogueId, "start")
                    ]
                }
            },
            "invalid_queued_node" => valid with
            {
                Progression = progression with
                {
                    QueuedDialogueScenes = [new SnapshotDialogueScene(GameContent.BootstrapDialogueId, "missing")]
                }
            },
            "queued_and_completed" => valid with
            {
                Progression = progression with
                {
                    CompletedDialogueEntries = [GameContent.BootstrapDialogueId]
                }
            },
            "unknown_completed_entry" => valid with
            {
                Progression = progression with { CompletedDialogueEntries = ["dialogues.missing"] }
            },
            "duplicate_completed_entry" => valid with
            {
                Progression = progression with
                {
                    CompletedDialogueEntries =
                    [
                        GameContent.BootstrapDialogueId,
                        GameContent.BootstrapDialogueId
                    ]
                }
            },
            "unknown_choice_entry" => valid with
            {
                Progression = progression with
                {
                    DialogueChoices = [choice with { EntryId = "dialogues.missing" }]
                }
            },
            "unknown_choice_node" => valid with
            {
                Progression = progression with
                {
                    DialogueChoices = [choice with { NodeId = "missing" }]
                }
            },
            "unknown_choice_reply" => valid with
            {
                Progression = progression with
                {
                    DialogueChoices = [choice with { ReplyId = "missing" }]
                }
            },
            "duplicate_choice" => valid with
            {
                Progression = progression with { DialogueChoices = [choice, choice] }
            },
            _ => throw new InvalidOperationException($"Unknown case '{caseName}'.")
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid, setup));
    }

    [Fact]
    public void GetJournalGuideQuery_FiltersEntriesByEffectiveUnlockedSet()
    {
        var fresh = TestGame.CreateEngine(TestSetup.Starter with { RandomSeed = 0 });
        Assert.Empty(fresh.ExecuteQuery(new GetJournalGuideQuery()).Entries);

        var unlocked = TestGame.CreateEngine(TestSetup.Starter with
        {
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.RemoteConnect, UnlockIds.DialogueCommand]
        });
        var guide = unlocked.ExecuteQuery(new GetJournalGuideQuery());
        Assert.Equal(
            ["guide.remote-connect", "guide.dialogue"],
            guide.Entries.Select(entry => entry.Id));
        Assert.Equal("NETWORK CONNECTION", guide.Entries[0].Title);
        Assert.Contains("connect <host>", guide.Entries[0].Content, StringComparison.Ordinal);
    }

    [Fact]
    public void InstallAugmentationsCommand_PrestigePreservesNarrativeCompletionAndClearsQueuedScene()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 42,
            InitialUnlocks = [UnlockIds.RemoteConnect],
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(
                GameContent.TestLabFactionId,
                FactionWorkKind.Hacking,
                ActivityMode.Focused),
            Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        ExecuteSuccess(
            engine,
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess, result.Message);
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Equal([GameContent.BootstrapDiscoveryId], publication.View.Narrative.Discoveries);
        Assert.Single(publication.View.Narrative.Entries);
        Assert.Equal(GameContent.BootstrapDiscoveryId, publication.View.Narrative.Entries[0].DefinitionId);
        Assert.Contains(UnlockIds.DialogueCommand, publication.View.Progression.Unlocked);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal([GameContent.BootstrapDiscoveryId], snapshot.Progression.Discoveries);
        Assert.Empty(snapshot.Progression.QueuedDialogueScenes);
        Assert.Equal(
            [new SnapshotDialogueChoice(GameContent.BootstrapDialogueId, "start", "query")],
            snapshot.Progression.DialogueChoices);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.True(restored.Current.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Equal([GameContent.BootstrapDiscoveryId], restored.Current.Narrative.Discoveries);
        var chooseAfterPrestige = restored.ExecuteCommand(
            new ChooseDialogueReplyCommand(GameContent.BootstrapDialogueId, "query"),
            Actor.Terminal);
        Assert.False(chooseAfterPrestige.IsSuccess);
        Assert.Equal("dialogue-not-queued", chooseAfterPrestige.RejectionCode);
    }

    [Fact]
    public void ProgressionState_CapturePermanent_PreservesCompletedDialogueDiscoveriesAndChoices()
    {
        var source = new ProgressionState();
        source.RecordDiscovery("discoveries.one");
        source.QueueDialogueScene("dialogues.one", "start");
        source.RecordDialogueChoice("dialogues.one", "start", "yes");
        source.AdvanceDialogueScene(source.FindQueuedDialogueScene("dialogues.one")!, "end");
        source.CompleteDialogueEntry("dialogues.one");
        source.AddEntry(ProgressionScope.Permanent, "entries.permanent", "Permanent.");
        source.AddEntry(ProgressionScope.Run, "entries.run", "Run.");

        var permanent = source.CapturePermanent();
        Assert.Equal(["discoveries.one"], permanent.Discoveries);
        Assert.Equal(["dialogues.one"], permanent.CompletedDialogueEntries);
        Assert.Equal(
            [new DialogueChoiceState("dialogues.one", "start", "yes")],
            permanent.DialogueChoices);
        Assert.Single(permanent.Entries);
        Assert.Equal("entries.permanent", permanent.Entries[0].DefinitionId);

        var target = new ProgressionState();
        target.QueueDialogueScene("dialogues.queued-run-scene", "start");
        target.RecordDiscovery("discoveries.temporary");
        target.CompleteDialogueEntry("dialogues.queued-run-scene");
        target.ReplacePermanent(permanent);

        Assert.True(target.IsDiscovered("discoveries.one"));
        Assert.False(target.IsDiscovered("discoveries.temporary"));
        Assert.True(target.IsDialogueEntryCompleted("dialogues.one"));
        Assert.False(target.IsDialogueEntryCompleted("dialogues.queued-run-scene"));
        Assert.Equal([new DialogueChoiceState("dialogues.one", "start", "yes")], target.DialogueChoices);
    }

    [Fact]
    public async Task GameRuntime_ReadingBootstrapLogWithRuleService_RecordsDiscoveryAndQueuesSceneOffLoop()
    {
        var fakeTime = new FakeTimeProvider();
        using var runtime = new GameRuntime(
            TestSetup.Starter with { RandomSeed = 0 },
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        using var rules = new ProgressionRuleService(runtime);
        var queued = new TaskCompletionSource<(DialogueSceneQueued Event, int ThreadId)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.OfType<DialogueSceneQueued>().Subscribe(gameEvent =>
            queued.TrySetResult((gameEvent, Environment.CurrentManagedThreadId)));

        await runtime.SendAsync(new ScanCommand(), Actor.Terminal, TestCancellation);
        var read = await runtime.SendAsync(
            new ReadFileCommand(GameContent.BootstrapLogPath),
            Actor.Terminal,
            TestCancellation);
        Assert.True(read.IsSuccess, read.Message);

        var (queuedEvent, threadId) = await queued.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        await runtime.QueryAsync(new GetMoneyQuery(), TestCancellation);

        Assert.NotEqual(runtime.LoopThreadId, threadId);
        Assert.Equal(GameContent.BootstrapDialogueId, queuedEvent.EntryId);
        Assert.Equal([GameContent.BootstrapDiscoveryId], runtime.Current.Narrative.Discoveries);
        Assert.Single(runtime.Current.Narrative.QueuedDialogueScenes);
        Assert.Contains(UnlockIds.DialogueCommand, runtime.Current.Progression.Unlocked);
    }

    private static void QueueBootstrapScene(GameEngine engine)
    {
        ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        ExecuteSuccess(
            engine,
            new ApplyRuleCommand(ProgressionRules.BootstrapLogId, BootstrapFileRead),
            Actor.System);
        engine.Commit();
    }

    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }
}
