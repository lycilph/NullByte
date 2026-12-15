using NullByte.Domain.Narrative;

namespace NullByte.Domain.Tests.Narrative;

public sealed class DialogueHistoryStateTests
{
    [Fact]
    public void MarkScenePending_WhenCalledTwice_QueuesOnlyOnce()
    {
        var state = new DialogueHistoryState();

        Assert.True(state.MarkScenePending("scene.first"));
        Assert.False(state.MarkScenePending("scene.first"));
        Assert.Equal(["scene.first"], state.PendingSceneIds);
    }

    [Fact]
    public void CompleteEntry_WhenTopicIsReplayed_ReplacesPreviousChoices()
    {
        var state = new DialogueHistoryState();

        Assert.True(state.CompleteEntry("topic.intro", false, ["reply.first"]));
        Assert.True(state.CompleteEntry("topic.intro", false, ["reply.second"]));

        Assert.True(state.IsEntryCompleted("topic.intro"));
        Assert.Equal(["reply.second"], state.GetCommittedReplyIds("topic.intro"));
    }

    [Fact]
    public void CompleteEntry_WhenSceneIsReplayed_PreservesOriginalChoices()
    {
        var state = new DialogueHistoryState();
        state.MarkScenePending("scene.first");

        Assert.True(state.CompleteEntry("scene.first", true, ["reply.first"]));
        Assert.False(state.IsScenePending("scene.first"));
        Assert.False(state.CompleteEntry("scene.first", true, ["reply.second"]));

        Assert.Equal(["reply.first"], state.GetCommittedReplyIds("scene.first"));
    }

    [Fact]
    public void Constructor_WhenPendingSceneIsAlreadyCompleted_Throws()
    {
        Assert.Throws<ArgumentException>(() => new DialogueHistoryState(
            completedEntryIds: ["scene.first"],
            pendingSceneIds: ["scene.first"]));
    }

    [Fact]
    public void CompleteEntry_WhenReplyIdsContainDuplicate_ThrowsWithoutChangingState()
    {
        var state = new DialogueHistoryState();

        Assert.Throws<ArgumentException>(() =>
            state.CompleteEntry("topic.intro", false, ["reply.first", "reply.first"]));

        Assert.False(state.IsEntryCompleted("topic.intro"));
        Assert.Empty(state.CommittedChoices);
    }
}
