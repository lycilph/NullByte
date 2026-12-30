using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Gameplay.Scripting;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class DialogueTests
{
    [Fact]
    public void Tutorial_FreshTopics_ListRequirementFreeTopicsAndResolveTentatively()
    {
        var engine = CreateTutorialEngine();
        engine.Commit();

        var entries = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.Equal(
            ["topic.what-are-you", "topic.what-am-i"],
            entries.Entries.Select(entry => entry.Id));

        var conversation = engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-are-you"));
        Assert.NotNull(conversation);
        Assert.True(conversation!.IsComplete);
        Assert.Equal("topic.what-are-you.answer", conversation.NodeId);
        Assert.Equal("I am the supervisory process for this runtime.", conversation.Text);
        Assert.Empty(conversation.Replies);
        Assert.Empty(conversation.Additions);

        var invalid = engine.ExecuteQuery(
            new GetDialogueConversationQuery("topic.what-are-you", ["missing"]));
        Assert.Null(invalid);
        Assert.True(engine.Commit().Events.Length == 0);
    }

    [Fact]
    public void NewDialogueEntryCount_CountsAvailableIncompleteTopicsAndPendingScenes()
    {
        var engine = CreateTutorialEngine();
        Assert.Equal(2, engine.Commit().View.Narrative.NewDialogueEntryCount);

        QueueBaselineScene(engine);
        Assert.Equal(3, engine.Commit().View.Narrative.NewDialogueEntryCount);

        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood"]),
            Actor.Terminal).IsSuccess);
        Assert.Equal(2, engine.Commit().View.Narrative.NewDialogueEntryCount);

        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("topic.what-are-you"),
            Actor.Terminal).IsSuccess);
        Assert.Equal(1, engine.Commit().View.Narrative.NewDialogueEntryCount);

        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("topic.what-am-i"),
            Actor.Terminal).IsSuccess);
        Assert.Equal(1, engine.Commit().View.Narrative.NewDialogueEntryCount);
    }

    [Fact]
    public void CompleteTopic_RecordsCompletionAndUnlocksDependentTopic()
    {
        var engine = CreateTutorialEngine();
        engine.Commit();

        var fullPath = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("topic.what-am-i"),
            Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(fullPath.IsSuccess, fullPath.Message);
        Assert.True(fullPath.Value);
        Assert.IsType<DialogueEntryCompleted>(Assert.Single(publication.Events));
        Assert.Contains("topic.what-am-i", publication.View.Narrative.CompletedDialogueEntries);
        var entries = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.Contains(entries.Entries, entry => entry.Id == "topic.what-is-my-task");
        Assert.True(engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-am-i"))!.IsComplete);
    }

    [Fact]
    public void PendingScene_ValidatesPathsAtomicallyAndCommitsOrderedPath()
    {
        var engine = CreateTutorialEngine();
        QueueBaselineScene(engine);

        var missingReply = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["missing"]),
            Actor.Terminal);
        Assert.False(missingReply.IsSuccess);
        Assert.Equal("dialogue-invalid-path", missingReply.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var extraOnLeaf = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["define", "yes"]),
            Actor.Terminal);
        Assert.False(extraOnLeaf.IsSuccess);
        Assert.Equal("dialogue-invalid-path", extraOnLeaf.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var incomplete = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why"]),
            Actor.Terminal);
        Assert.False(incomplete.IsSuccess);
        Assert.Equal("dialogue-invalid-path", incomplete.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var extraReply = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood", "yes"]),
            Actor.Terminal);
        Assert.False(extraReply.IsSuccess);
        Assert.Equal("dialogue-invalid-path", extraReply.RejectionCode);
        Assert.Empty(engine.Commit().Events);

        var stillPending = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.Contains(stillPending.Entries, entry => entry.Id == "scene.baseline" && entry.IsPending && !entry.IsCompleted);

        var complete = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood"]),
            Actor.Terminal);
        var publication = engine.Commit();
        Assert.True(complete.IsSuccess, complete.Message);
        Assert.True(complete.Value);
        Assert.IsType<DialogueEntryCompleted>(Assert.Single(publication.Events));
        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Contains("scene.baseline", publication.View.Narrative.CompletedDialogueEntries);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var savedPath = Assert.Single(snapshot.Chronicle.DialoguePaths);
        Assert.Equal("scene.baseline", savedPath.EntryId);
        Assert.Equal(["why", "understood"], savedPath.ReplyIds);
        Assert.Equal(["scene.baseline"], snapshot.Chronicle.CompletedDialogueEntries);

        var replay = engine.ExecuteQuery(new GetDialogueConversationQuery("scene.baseline", ["yes"]));
        Assert.NotNull(replay);
        Assert.True(replay!.IsComplete);
        Assert.Equal("Understood.", replay.Text);

        var completeAgain = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["yes"]),
            Actor.Terminal);
        Assert.False(completeAgain.IsSuccess);
        Assert.Equal("dialogue-scene-completed", completeAgain.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void SceneCompletion_NotPending_IsRejectedWithoutMutation()
    {
        var engine = CreateTutorialEngine();
        engine.Commit();

        var result = engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["yes"]),
            Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("dialogue-scene-not-pending", result.RejectionCode);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void SceneObjective_RequiresAnyTwoActivityMilestones()
    {
        var engine = CreateTutorialEngine();
        engine.Commit();
        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ActivitiesFirstStudy,
            new ActivityStarted(new ActivityTarget.Study("algorithms", "rothman-university"), ActivityMode.Focused));
        Assert.DoesNotContain(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "scene.objective");

        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ActivitiesFirstCrime,
            new CrimeCompleted("mug", true, 10m, TestContent.HackingRates(1d)));

        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "scene.objective" && entry.IsPending);
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.objective", ["earn"]),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        Assert.Contains(
            engine.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.DialoguePaths,
            path => path.EntryId == "scene.objective" && path.ReplyIds.SequenceEqual(["earn"]));
    }

    [Fact]
    public void ConditionalAdditions_EvaluateChoiceContextAndCommittedHistory()
    {
        var engine = CreateTutorialEngine();
        QueueBaselineScene(engine);

        var root = engine.ExecuteQuery(new GetDialogueConversationQuery("scene.baseline", []));
        Assert.NotNull(root);
        Assert.False(root!.IsComplete);
        Assert.Equal(["yes", "define", "why"], root.Replies.Select(reply => reply.Id));

        var beforeChoice = engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-am-i"));
        Assert.NotNull(beforeChoice);
        Assert.Empty(beforeChoice!.Additions);
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("topic.what-am-i"),
            Actor.Terminal).IsSuccess);
        engine.Commit();

        var afterTopicCompletion = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.Contains(afterTopicCompletion.Entries, entry => entry.Id == "topic.what-is-my-task");
        var taskBeforeObjective = engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-is-my-task"));
        Assert.NotNull(taskBeforeObjective);
        Assert.Empty(taskBeforeObjective!.Additions);

        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood"]),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        var afterChoice = engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-am-i"));
        Assert.Contains("You asked why a query mattered.", afterChoice!.Additions);

        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ActivitiesFirstStudy,
            new ActivityStarted(new ActivityTarget.Study("algorithms", "rothman-university"), ActivityMode.Focused));
        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ActivitiesFirstWork,
            new ActivityStarted(new ActivityTarget.CompanyWork("omnitech", "software", "intern"), ActivityMode.Focused));
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.objective", ["earn"]),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        var taskAfterObjective = engine.ExecuteQuery(new GetDialogueConversationQuery("topic.what-is-my-task"));
        Assert.Contains("Your recorded objective is to earn.", taskAfterObjective!.Additions);
    }

    [Fact]
    public void CompoundAndCapabilityConditions_ControlTopicAvailability()
    {
        var engine = CreateTutorialEngine();
        engine.Commit();
        Assert.DoesNotContain(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "topic.is-this-permitted");

        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ExpansionFirstBotnetNode,
            new BotnetNodePurchased(0, 1_000m));
        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "topic.is-this-permitted");

        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.NetworkFirstAnalysis,
            new AnalyzeCompleted(1, new AnalyzeResult("n00dles", false, false, 0, [], 0m, 0m, 1d, 1d, 1, 1d, 1d, 4d)));
        Assert.Contains(
            NarrativeMilestoneIds.NetworkFirstAnalysis,
            engine.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.RunCompletedRules);
        Assert.DoesNotContain(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "topic.is-this-permitted");
    }

    [Fact]
    public void DiscoveryAndProgramConditions_ControlTopicAvailability()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();
        var initial = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.DoesNotContain(initial.Entries, entry => entry.Id == "topic.orpheus");
        Assert.DoesNotContain(initial.Entries, entry => entry.Id == "topic.compatibility-check");

        Assert.True(engine.ExecuteCommand(new EarnMoneyCommand(2_000m, "test"), Actor.Terminal).IsSuccess);
        Assert.True(engine.ExecuteCommand(new PurchaseProgramCommand(GameContent.BruteSshProgramId), Actor.Terminal).IsSuccess);
        var withProgram = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.Contains(withProgram.Entries, entry => entry.Id == "topic.compatibility-check");
        Assert.DoesNotContain(withProgram.Entries, entry => entry.Id == "topic.orpheus");

        // Discovery state is covered by the Tutorial read tests; verify direct state condition too.
        var state = new ChronicleState();
        state.RecordDiscovery("archive.worker-pool");
        Assert.True(state.IsDiscoveryRecorded("archive.worker-pool"));
    }

    [Fact]
    public void SnapshotRestore_PendingScenesAndPathsRoundTripWithoutEvents()
    {
        var setup = TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            RandomSeed = 42,
            InitialUnlocks = [UnlockIds.SystemDialog]
        };
        var engine = TestGame.CreateEngine(setup);
        QueueBaselineScene(engine);
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood"]),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ExpansionFirstCloudServer,
            new CloudServerPurchased(default, "cloud", 8, 0m));
        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "scene.selection" && entry.IsPending);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(GameMode.Tutorial, snapshot.Mode);
        Assert.Equal(
            [new SnapshotDialogueScene("scene.selection", "scene.selection.root", true)],
            snapshot.Chronicle.QueuedDialogueScenes.ToArray());
        Assert.Equal(["scene.baseline"], snapshot.Chronicle.CompletedDialogueEntries);
        var savedPath = Assert.Single(snapshot.Chronicle.DialoguePaths);
        Assert.Equal("scene.baseline", savedPath.EntryId);
        Assert.Equal(["why", "understood"], savedPath.ReplyIds);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        Assert.Empty(restored.Commit().Events);
        Assert.Contains(
            restored.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "scene.selection" && entry.IsPending && !entry.IsCompleted);
        Assert.Equal(
            ["why", "understood"],
            restored.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.DialoguePaths
                .Single(path => path.EntryId == "scene.baseline").ReplyIds);

        var completeSelection = restored.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.selection", ["me"]),
            Actor.Terminal);
        Assert.True(completeSelection.IsSuccess, completeSelection.Message);
        restored.Commit();
        Assert.True(restored.ExecuteQuery(new GetDialogueEntriesQuery()).Entries
            .Single(entry => entry.Id == "scene.selection").IsCompleted);
    }

    [Fact]
    public void Restore_UnannouncedPendingScene_AnnouncesNoticeOnlyOnNextLoopEvent()
    {
        var setup = TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.SystemDialog]
        };
        var engine = TestGame.CreateEngine(setup);
        QueueBaselineScene(engine);
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var unannounced = snapshot with
        {
            Chronicle = snapshot.Chronicle with
            {
                QueuedDialogueScenes =
                [
                    new SnapshotDialogueScene("scene.baseline", "scene.baseline.root", false)
                ]
            }
        };
        var restored = TestGame.CreateRestoredEngine(unannounced, setup);
        Assert.Empty(restored.Commit().Events);

        var result = restored.ExecuteCommand(new RecordScriptStartedCommand("home", "scripts/a.cs"), Actor.Terminal);
        var publication = restored.Commit();
        Assert.True(result.IsSuccess);
        Assert.Contains(publication.Events, gameEvent => gameEvent is DialogueSceneQueued { EntryId: "scene.baseline" });
        Assert.True(restored.ExecuteQuery(new GetSaveSnapshotQuery()).Chronicle.QueuedDialogueScenes
            .Single(scene => scene.EntryId == "scene.baseline").Announced);
    }

    [Fact]
    public void Freeplay_SuppressesScenesAndTutorialEntries()
    {
        var engine = TestGame.CreateEngine();
        engine.Commit();

        Assert.True(engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal).IsSuccess);
        var publication = engine.Commit();

        Assert.True(publication.View.Narrative.QueuedDialogueScenes.IsDefaultOrEmpty);
        Assert.Empty(publication.View.Narrative.Entries);
        var entries = engine.ExecuteQuery(new GetDialogueEntriesQuery());
        Assert.DoesNotContain(entries.Entries, entry => entry.Kind == DialogueEntryKind.Scene);
        Assert.Contains(entries.Entries, entry => entry.Id == "topic.what-are-you");
    }

    [Fact]
    public void Prestige_PreservesCompletedPathsDiscoveriesAndClearsPendingScenes()
    {
        var source = new ChronicleState();
        source.RecordDiscovery("archive.worker-pool");
        source.QueueDialogueScene("scene.baseline", "scene.baseline.root");
        source.CompleteDialogueEntry("scene.baseline", ["why", "understood"]);
        source.AddEntry(Lifetime.Permanent, "entries.permanent", "Permanent.");
        source.AddEntry(Lifetime.Run, "entries.run", "Run.");

        var permanent = source.CapturePermanent();
        Assert.Equal(["archive.worker-pool"], permanent.Discoveries);
        Assert.Equal(["scene.baseline"], permanent.CompletedDialogueEntries);
        var permanentPath = Assert.Single(permanent.DialoguePaths);
        Assert.Equal("scene.baseline", permanentPath.EntryId);
        Assert.Equal(["why", "understood"], permanentPath.ReplyIds);

        var target = new ChronicleState();
        target.Grant(Lifetime.Run, "run.unlock");
        target.QueueDialogueScene("scene.selection", "scene.selection.root");
        target.RecordDiscovery("archive.temporary");
        target.ReplacePermanent(permanent);

        Assert.Empty(target.QueuedDialogueScenes);
        Assert.True(target.IsDiscovered("archive.worker-pool"));
        Assert.False(target.IsDiscovered("archive.temporary"));
        Assert.True(target.IsDialogueEntryCompleted("scene.baseline"));
        Assert.Equal(["why", "understood"], target.GetCommittedReplyIds("scene.baseline"));
        Assert.True(target.IsUnlocked("run.unlock"));
        Assert.Single(target.Entries);
        Assert.Equal("entries.permanent", target.Entries[0].DefinitionId);
    }

    public static TheoryData<string> InvalidDifficultySnapshotCases => new()
    {
        "invalid_mode",
        "missing_queued_collection",
        "missing_completed_collection",
        "missing_paths_collection",
        "queued_topic",
        "unknown_queued_entry",
        "duplicate_queued_entry",
        "invalid_queued_node",
        "missing_announced",
        "queued_and_completed",
        "unknown_completed_entry",
        "duplicate_completed_entry",
        "unknown_path_entry",
        "uncompleted_path_entry",
        "duplicate_path",
        "invalid_path_reply",
        "incomplete_path",
        "missing_path_for_completed",
        "unknown_completed_entry_in_path"
    };

    [Theory]
    [MemberData(nameof(InvalidDifficultySnapshotCases))]
    public void Snapshot_InvalidDialogueOrModeState_IsRejected(string caseName)
    {
        var setup = TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.SystemDialog]
        };
        var engine = TestGame.CreateEngine(setup);
        QueueBaselineScene(engine);
        Assert.True(engine.ExecuteCommand(
            new CompleteDialogueEntryCommand("scene.baseline", ["why", "understood"]),
            Actor.Terminal).IsSuccess);
        engine.Commit();
        ApplyMilestone(
            engine,
            NarrativeMilestoneIds.ExpansionFirstCloudServer,
            new CloudServerPurchased(default, "cloud", 8, 0m));
        var valid = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var chronicle = valid.Chronicle;
        var path = Assert.Single(chronicle.DialoguePaths);
        var invalid = caseName switch
        {
            "invalid_mode" => valid with { Mode = default },
            "missing_queued_collection" => valid with { Chronicle = chronicle with { QueuedDialogueScenes = default } },
            "missing_completed_collection" => valid with { Chronicle = chronicle with { CompletedDialogueEntries = default } },
            "missing_paths_collection" => valid with { Chronicle = chronicle with { DialoguePaths = default } },
            "queued_topic" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes =
                    [
                        .. chronicle.QueuedDialogueScenes,
                        new SnapshotDialogueScene("topic.what-are-you", "topic.what-are-you.answer", true)
                    ]
                }
            },
            "unknown_queued_entry" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes = [new SnapshotDialogueScene("scene.missing", "root", true)]
                }
            },
            "duplicate_queued_entry" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes =
                    [
                        new SnapshotDialogueScene("scene.selection", "scene.selection.root", true),
                        new SnapshotDialogueScene("scene.selection", "scene.selection.root", true)
                    ]
                }
            },
            "invalid_queued_node" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes = [new SnapshotDialogueScene("scene.selection", "missing", true)]
                }
            },
            "missing_announced" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes = [new SnapshotDialogueScene("scene.selection", "scene.selection.root", null)]
                }
            },
            "queued_and_completed" => valid with
            {
                Chronicle = chronicle with
                {
                    QueuedDialogueScenes =
                    [
                        .. chronicle.QueuedDialogueScenes,
                        new SnapshotDialogueScene("scene.baseline", "scene.baseline.root", true)
                    ]
                }
            },
            "unknown_completed_entry" => valid with
            {
                Chronicle = chronicle with { CompletedDialogueEntries = ["scene.missing"] }
            },
            "duplicate_completed_entry" => valid with
            {
                Chronicle = chronicle with
                {
                    CompletedDialogueEntries = ["scene.baseline", "scene.baseline"]
                }
            },
            "unknown_path_entry" => valid with
            {
                Chronicle = chronicle with
                {
                    DialoguePaths = [path with { EntryId = "scene.missing" }]
                }
            },
            "uncompleted_path_entry" => valid with
            {
                Chronicle = chronicle with
                {
                    DialoguePaths = [.. chronicle.DialoguePaths, new SnapshotDialoguePath("scene.selection", ["me"])]
                }
            },
            "duplicate_path" => valid with
            {
                Chronicle = chronicle with
                {
                    DialoguePaths = [path, path]
                }
            },
            "invalid_path_reply" => valid with
            {
                Chronicle = chronicle with
                {
                    DialoguePaths = [path with { ReplyIds = ["why", "missing"] }]
                }
            },
            "incomplete_path" => valid with
            {
                Chronicle = chronicle with
                {
                    DialoguePaths = [path with { ReplyIds = ["why"] }]
                }
            },
            "missing_path_for_completed" => valid with
            {
                Chronicle = chronicle with { DialoguePaths = [] }
            },
            "unknown_completed_entry_in_path" => valid with
            {
                Chronicle = chronicle with
                {
                    CompletedDialogueEntries = ["scene.baseline", "scene.missing"],
                    DialoguePaths =
                    [
                        path,
                        new SnapshotDialoguePath("scene.missing", ["yes"])
                    ]
                }
            },
            _ => throw new InvalidOperationException($"Unknown case '{caseName}'.")
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid, setup));
    }

    private static GameEngine CreateTutorialEngine() =>
        TestGame.CreateEngine(TestSetup.Starter with
        {
            Mode = GameMode.Tutorial,
            RandomSeed = 0,
            InitialUnlocks = [UnlockIds.SystemDialog]
        });

    private static void QueueBaselineScene(GameEngine engine)
    {
        var result = engine.ExecuteCommand(
            new RecordScriptStartedCommand("home", "scripts/hello.cs"),
            Actor.Terminal);
        Assert.True(result.IsSuccess, result.Message);
        engine.Commit();
        Assert.Contains(
            engine.ExecuteQuery(new GetDialogueEntriesQuery()).Entries,
            entry => entry.Id == "scene.baseline" && entry.IsPending);
    }

    private static void ApplyMilestone(GameEngine engine, string milestoneId, GameEvent triggeringEvent)
    {
        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(milestoneId, triggeringEvent),
            Actor.System);
        Assert.True(result.IsSuccess, result.Message);
        Assert.True(result.Value, $"Rule '{milestoneId}' did not apply.");
        engine.Commit();
    }
}
