using NullByte.Domain.Progression;

namespace NullByte.Domain.Tests.Progression;

public sealed class GameProgressionStateTests
{
    [Fact]
    public void Constructor_DefaultsToTutorialWithNewRunIdentity()
    {
        var first = new GameProgressionState();
        var second = new GameProgressionState();

        Assert.Equal(ProgressionMode.Tutorial, first.Mode);
        Assert.NotEqual(Guid.Empty, first.RunId);
        Assert.NotEqual(first.RunId, second.RunId);
        Assert.Empty(first.CompletedMilestoneIds);
        Assert.False(first.HasResolvedHackAttempt);
    }

    [Fact]
    public void CompleteMilestone_TutorialMode_CompletesOnlyOnce()
    {
        var state = new GameProgressionState();

        var first = state.CompleteMilestone("tutorial.scan");
        var second = state.CompleteMilestone("tutorial.scan");

        Assert.True(first);
        Assert.False(second);
        Assert.True(state.HasCompletedMilestone("tutorial.scan"));
        Assert.Equal(["tutorial.scan"], state.CompletedMilestoneIds);
    }

    [Fact]
    public void CompleteMilestone_FreeplayMode_DoesNotRecordTutorialProgress()
    {
        var state = new GameProgressionState(ProgressionMode.Freeplay);

        var completed = state.CompleteMilestone("tutorial.scan");

        Assert.False(completed);
        Assert.Empty(state.CompletedMilestoneIds);
    }

    [Fact]
    public void StartNewRun_ClearsRunScopedMilestonesAndCreatesNewIdentity()
    {
        var state = new GameProgressionState();
        state.CompleteMilestone("tutorial.scan");
        state.MarkHackAttemptResolved();
        var previousRunId = state.RunId;

        state.StartNewRun(ProgressionMode.Tutorial);

        Assert.NotEqual(previousRunId, state.RunId);
        Assert.Equal(ProgressionMode.Tutorial, state.Mode);
        Assert.Empty(state.CompletedMilestoneIds);
        Assert.False(state.HasResolvedHackAttempt);
    }

    [Fact]
    public void MarkHackAttemptResolved_ConsumesGuarantee()
    {
        var state = new GameProgressionState();

        state.MarkHackAttemptResolved();

        Assert.True(state.HasResolvedHackAttempt);
    }

    [Fact]
    public void Constructor_RestoresTutorialMilestonesAndRunIdentity()
    {
        var runId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

        var state = new GameProgressionState(
            ProgressionMode.Tutorial,
            runId,
            ["tutorial.scan", "tutorial.connect"]);

        Assert.Equal(runId, state.RunId);
        Assert.Equal(["tutorial.connect", "tutorial.scan"], state.CompletedMilestoneIds);
    }

    [Fact]
    public void Constructor_FreeplayWithCompletedMilestones_Throws()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new GameProgressionState(ProgressionMode.Freeplay, completedMilestoneIds: ["tutorial.scan"]));

        Assert.Contains("Freeplay", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Constructor_DuplicateMilestones_Throws()
    {
        var exception = Assert.Throws<ArgumentException>(() =>
            new GameProgressionState(completedMilestoneIds: ["tutorial.scan", "tutorial.scan"]));

        Assert.Contains("duplicated", exception.Message, StringComparison.Ordinal);
    }
}
