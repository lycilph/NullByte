namespace NullByte.Domain.Progression;

/// <summary>Run-scoped Tutorial/Freeplay progression and one-time milestone completion state.</summary>
public sealed class GameProgressionState
{
    private readonly HashSet<string> completedMilestoneIds = new(StringComparer.Ordinal);

    public GameProgressionState(
        ProgressionMode mode = ProgressionMode.Tutorial,
        Guid? runId = null,
        IEnumerable<string>? completedMilestoneIds = null,
        bool hasResolvedHackAttempt = false)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (runId == Guid.Empty)
            throw new ArgumentException("A progression run ID cannot be empty.", nameof(runId));

        Mode = mode;
        RunId = runId ?? Guid.NewGuid();
        HasResolvedHackAttempt = hasResolvedHackAttempt;

        if (completedMilestoneIds is null)
            return;

        foreach (var milestoneId in completedMilestoneIds)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(milestoneId);
            if (!this.completedMilestoneIds.Add(milestoneId))
                throw new ArgumentException($"Milestone '{milestoneId}' is duplicated.", nameof(completedMilestoneIds));
        }

        if (Mode == ProgressionMode.Freeplay && this.completedMilestoneIds.Count > 0)
            throw new ArgumentException("Freeplay progression cannot contain completed tutorial milestones.", nameof(completedMilestoneIds));
    }

    public ProgressionMode Mode { get; private set; }

    public Guid RunId { get; private set; }

    /// <summary>Whether the one-time first-hack guarantee has already been consumed.</summary>
    public bool HasResolvedHackAttempt { get; private set; }

    /// <summary>Records a hack that reached its resolution point; canceled operations never call this.</summary>
    public void MarkHackAttemptResolved() => HasResolvedHackAttempt = true;

    public IReadOnlyCollection<string> CompletedMilestoneIds =>
        completedMilestoneIds.Order(StringComparer.Ordinal).ToArray();

    public bool HasCompletedMilestone(string milestoneId) =>
        !string.IsNullOrWhiteSpace(milestoneId) && completedMilestoneIds.Contains(milestoneId);

    /// <summary>Completes a milestone once in Tutorial mode; Freeplay deliberately ignores tutorial milestones.</summary>
    public bool CompleteMilestone(string milestoneId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(milestoneId);
        return Mode == ProgressionMode.Tutorial && completedMilestoneIds.Add(milestoneId);
    }

    /// <summary>Starts a fresh progression run, clearing all run-scoped milestone completion.</summary>
    public void StartNewRun(ProgressionMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));

        Mode = mode;
        RunId = Guid.NewGuid();
        completedMilestoneIds.Clear();
        HasResolvedHackAttempt = false;
    }
}

/// <summary>Controls whether tutorial progression is active or all authored capabilities are available.</summary>
public enum ProgressionMode
{
    Tutorial,
    Freeplay
}
