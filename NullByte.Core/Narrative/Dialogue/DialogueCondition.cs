using NullByte.Core.Domain;

namespace NullByte.Core.Narrative.Dialogue;

/// <summary>
/// A requirement on narrative state: it decides whether a dialogue entry is available or whether an extra
/// line is added to a SYSTEM answer. Conditions only read state; they never change it.
/// </summary>
public abstract record DialogueCondition
{
    public abstract bool IsMet(NarrativeState state);

    /// <summary>Met once a tutorial milestone is complete. Milestones are not tracked in Freeplay, so such a condition is never met there.</summary>
    public static DialogueCondition Milestone(string milestoneId) => new MilestoneCondition(milestoneId);

    /// <summary>Met once at least <paramref name="count"/> of the given milestones are complete.</summary>
    public static DialogueCondition AtLeastMilestones(int count, params string[] milestoneIds)
        => new AtLeastMilestonesCondition(count, milestoneIds);

    /// <summary>Met once the player has read a discovery file.</summary>
    public static DialogueCondition Discovered(string discoveryId) => new DiscoveredCondition(discoveryId);

    /// <summary>Met once a dialogue entry (topic or scene) has been finished.</summary>
    public static DialogueCondition Completed(string entryId) => new CompletedCondition(entryId);

    /// <summary>Met once the player chose a reply at a node of a finished conversation.</summary>
    public static DialogueCondition Chose(string nodeId, string replyId) => new ChoseCondition(nodeId, replyId);
}

public sealed record MilestoneCondition(string MilestoneId) : DialogueCondition
{
    public override bool IsMet(NarrativeState state) => state.CompletedMilestones.Contains(MilestoneId);
}

public sealed record AtLeastMilestonesCondition(int Count, IReadOnlyList<string> MilestoneIds) : DialogueCondition
{
    public override bool IsMet(NarrativeState state)
        => MilestoneIds.Count(state.CompletedMilestones.Contains) >= Count;
}

public sealed record DiscoveredCondition(string DiscoveryId) : DialogueCondition
{
    public override bool IsMet(NarrativeState state) => state.DiscoveredDiscoveries.Contains(DiscoveryId);
}

public sealed record CompletedCondition(string EntryId) : DialogueCondition
{
    public override bool IsMet(NarrativeState state) => state.CompletedDialogues.Contains(EntryId);
}

public sealed record ChoseCondition(string NodeId, string ReplyId) : DialogueCondition
{
    public override bool IsMet(NarrativeState state) => state.HasChosen(NodeId, ReplyId);
}
