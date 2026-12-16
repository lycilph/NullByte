using System.Collections.Immutable;
using NullByte.Core.Conditions;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.Narrative;
using NullByte.Domain;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Core.Tests.Narrative;

public sealed class DialogueRuntimeTests
{
    [Fact]
    public void GetEntries_ShowsTopicsAndOnlyPendingScenes()
    {
        var state = CreateState();
        state.DialogueHistory.MarkScenePending("scene.pending");
        var runtime = CreateRuntime(
            CreateEntry("topic.available", DialogueEntryKind.Topic),
            CreateEntry("scene.pending", DialogueEntryKind.Scene),
            CreateEntry("scene.not-pending", DialogueEntryKind.Scene));

        var entries = runtime.GetEntries(state);

        Assert.Equal(new[] { "topic.available", "scene.pending" }, entries.Select(entry => entry.Id));
        Assert.True(entries.Single(entry => entry.Id == "scene.pending").IsPending);
    }

    [Fact]
    public void GetConversation_ResolvesPathAndEvaluatesAdditionsAgainstTentativeChoices()
    {
        var state = CreateState();
        var runtime = CreateRuntime(CreateBranchingEntry("topic.branch"));

        var view = runtime.GetConversation(state, "topic.branch", ["reply.accept"]);

        Assert.NotNull(view);
        Assert.Equal("node.follow-up", view.NodeId);
        Assert.Equal("Follow-up node.", view.Text);
        Assert.Equal(new[] { "Conditional addition." }, view.Additions);
        Assert.Equal("reply.finish", Assert.Single(view.Replies).Id);
        Assert.False(state.DialogueHistory.IsEntryCompleted("topic.branch"));
    }

    [Fact]
    public void GetConversation_InvalidReplyPath_ReturnsNull()
    {
        var runtime = CreateRuntime(CreateBranchingEntry("topic.branch"));

        Assert.Null(runtime.GetConversation(CreateState(), "topic.branch", ["reply.unknown"]));
        Assert.Null(runtime.GetConversation(CreateState(), "topic.branch", ["reply.accept", "reply.unknown"]));
        Assert.Null(runtime.GetConversation(CreateState(), "topic.branch", ["reply.accept", "reply.finish", "reply.extra"]));
    }

    [Fact]
    public void TryComplete_IncompleteOrInvalidPath_DoesNotMutateHistory()
    {
        var state = CreateState();
        var runtime = CreateRuntime(CreateBranchingEntry("topic.branch"));

        Assert.False(runtime.TryComplete(
            state, "topic.branch", DialogueEntryKind.Topic, ["reply.accept"],
            out _, out _));
        Assert.False(runtime.TryComplete(
            state, "topic.branch", DialogueEntryKind.Topic, ["reply.unknown"],
            out _, out _));

        Assert.False(state.DialogueHistory.IsEntryCompleted("topic.branch"));
        Assert.Empty(state.DialogueHistory.CommittedChoices);
    }

    [Fact]
    public void GetConversation_WhenRootNodeHasNoReplies_ReturnsCompletedConversation()
    {
        var runtime = CreateRuntime(CreateLeafEntry("topic.single-node"));

        var view = runtime.GetConversation(CreateState(), "topic.single-node", []);

        Assert.NotNull(view);
        Assert.True(view.IsComplete);
        Assert.Equal("A complete single-node response.", view.Text);
        Assert.Empty(view.Replies);
    }

    [Fact]
    public void GetConversation_LeafNode_PreservesConditionalAdditions()
    {
        const string entryId = "topic.leaf-addition";
        var entry = new DialogueEntry(
            entryId,
            DialogueEntryKind.Topic,
            "act1",
            "system",
            entryId,
            "root",
            null,
            null,
            [
                new DialogueNode(
                    "root",
                    "Choose.",
                    [new DialogueReply("reply.accept", "Accept.", "leaf")],
                    []),
                new DialogueNode(
                    "leaf",
                    "Final response.",
                    [],
                    [
                        new DialogueAddition(
                            "addition.final",
                            "A final conditional observation.",
                            new DialogueChoiceRecordedGameCondition(entryId, "reply.accept"))
                    ])
            ]);
        var runtime = CreateRuntime(entry);

        var view = runtime.GetConversation(CreateState(), entryId, ["reply.accept"]);

        Assert.NotNull(view);
        Assert.True(view.IsComplete);
        Assert.Equal(new[] { "A final conditional observation." }, view.Additions);
    }

    [Fact]
    public void TryComplete_WhenSelectedPathEndsAtLeafNode_CompletesEntry()
    {
        var state = CreateState();
        var runtime = CreateRuntime(
            new DialogueEntry(
                "topic.leaf",
                DialogueEntryKind.Topic,
                "act1",
                "system",
                "topic.leaf",
                "root",
                null,
                null,
                [
                    new DialogueNode(
                        "root",
                        "Choose.",
                        [new DialogueReply("reply.open", "Open.", "leaf")],
                        []),
                    new DialogueNode("leaf", "The final response.", [], [])
                ]));

        Assert.True(runtime.TryComplete(
            state, "topic.leaf", DialogueEntryKind.Topic, ["reply.open"],
            out _, out _));

        Assert.True(state.DialogueHistory.IsEntryCompleted("topic.leaf"));
        Assert.Equal(new[] { "reply.open" }, state.DialogueHistory.GetCommittedReplyIds("topic.leaf"));
    }

    private static DialogueEntry CreateLeafEntry(string id) =>
        new(
            id,
            DialogueEntryKind.Topic,
            "act1",
            "system",
            id,
            "root",
            null,
            null,
            [new DialogueNode("root", "A complete single-node response.", [], [])]);

    [Fact]
    public void TryComplete_TopicReplay_ReplacesPreviouslyCommittedChoices()
    {
        var state = CreateState();
        var runtime = CreateRuntime(CreateEntry("topic.replay"));

        Assert.True(runtime.TryComplete(
            state, "topic.replay", DialogueEntryKind.Topic, ["reply.first"],
            out _, out _));
        Assert.True(runtime.TryComplete(
            state, "topic.replay", DialogueEntryKind.Topic, ["reply.second"],
            out _, out _));

        Assert.Equal(new[] { "reply.second" }, state.DialogueHistory.GetCommittedReplyIds("topic.replay"));
    }

    [Fact]
    public void TryComplete_SceneRequiresPendingAndCanOnlyCompleteOnce()
    {
        var state = CreateState();
        var runtime = CreateRuntime(CreateEntry("scene.once", DialogueEntryKind.Scene));

        Assert.False(runtime.TryComplete(
            state, "scene.once", DialogueEntryKind.Scene, ["reply.finish"],
            out var notPendingCode, out _));
        Assert.Equal("dialogue-scene-not-pending", notPendingCode);
        Assert.False(state.DialogueHistory.IsEntryCompleted("scene.once"));

        state.DialogueHistory.MarkScenePending("scene.once");
        Assert.True(runtime.TryComplete(
            state, "scene.once", DialogueEntryKind.Scene, ["reply.finish"],
            out _, out _));
        Assert.True(state.DialogueHistory.IsEntryCompleted("scene.once"));
        Assert.False(state.DialogueHistory.IsScenePending("scene.once"));

        Assert.False(runtime.TryComplete(
            state, "scene.once", DialogueEntryKind.Scene, ["reply.finish"],
            out var completedCode, out _));
        Assert.Equal("dialogue-scene-completed", completedCode);
        Assert.Equal(new[] { "reply.finish" }, state.DialogueHistory.GetCommittedReplyIds("scene.once"));
    }

    [Fact]
    public void GetConversation_CompletedScene_ReplaysOriginalCommittedChoices()
    {
        var state = CreateState();
        state.DialogueHistory.MarkScenePending("scene.replay");
        var runtime = CreateRuntime(CreateEntry("scene.replay", DialogueEntryKind.Scene));

        Assert.True(runtime.TryComplete(
            state, "scene.replay", DialogueEntryKind.Scene, ["reply.finish"],
            out _, out _));

        var entry = Assert.Single(runtime.GetEntries(state));
        Assert.True(entry.IsCompleted);
        Assert.False(entry.IsPending);

        var replay = runtime.GetConversation(state, "scene.replay", []);

        Assert.NotNull(replay);
        Assert.True(replay.IsComplete);
        Assert.Equal("Finished.", replay.Text);
        Assert.Equal(new[] { "reply.finish" }, state.DialogueHistory.GetCommittedReplyIds("scene.replay"));
    }

    private static DialogueRuntime CreateRuntime(params DialogueEntry[] entries) =>
        new(
            new NarrativeCatalog([], [], entries.ToImmutableArray()),
            new CapabilityAvailability(ProgramCatalog.Empty));

    private static DialogueEntry CreateEntry(string id, DialogueEntryKind kind = DialogueEntryKind.Topic) =>
        new(
            id,
            kind,
            "act1",
            "system",
            id,
            "root",
            null,
            null,
            [
                new DialogueNode(
                    "root",
                    "Root node.",
                    [
                        new DialogueReply("reply.finish", "Finished.", null),
                        new DialogueReply("reply.first", "First choice.", null),
                        new DialogueReply("reply.second", "Second choice.", null)
                    ],
                    []),
                new DialogueNode("terminal", "Terminal node.", [new DialogueReply("reply.finish", "Finished.", null)], [])
            ]);

    private static DialogueEntry CreateBranchingEntry(string id) =>
        new(
            id,
            DialogueEntryKind.Topic,
            "act1",
            "system",
            id,
            "root",
            null,
            null,
            [
                new DialogueNode(
                    "root",
                    "Root node.",
                    [
                        new DialogueReply("reply.accept", "Accept.", "node.follow-up"),
                        new DialogueReply("reply.finish", "Finish now.", null)
                    ],
                    []),
                new DialogueNode(
                    "node.follow-up",
                    "Follow-up node.",
                    [new DialogueReply("reply.finish", "Finish.", null)],
                    [
                        new DialogueAddition(
                            "addition.accepted",
                            "Conditional addition.",
                            new DialogueChoiceRecordedGameCondition(id, "reply.accept"))
                    ])
            ]);

    private static GameState CreateState() =>
        new(new Player(1_000m), new Network(), DateTimeOffset.UnixEpoch);
}
