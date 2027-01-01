using System.Collections.Immutable;

namespace NullByte.Core.Content;

public abstract record NarrativeCondition;

public sealed record AllOfCondition(ImmutableArray<NarrativeCondition> Conditions) : NarrativeCondition;

public sealed record AnyOfCondition(ImmutableArray<NarrativeCondition> Conditions) : NarrativeCondition;

public sealed record NotCondition(NarrativeCondition Condition) : NarrativeCondition;

public sealed record MilestoneCompletedCondition(string MilestoneId) : NarrativeCondition;

public sealed record DialogueEntryCompletedCondition(string EntryId) : NarrativeCondition;

public sealed record DialogueChoiceRecordedCondition(string EntryId, string ReplyId) : NarrativeCondition;

public sealed record DiscoveryReadCondition(string DiscoveryId) : NarrativeCondition;

public sealed record CapabilityAvailableCondition(string CapabilityId) : NarrativeCondition;

public sealed record ProgramOwnedCondition(string ProgramId) : NarrativeCondition;

public sealed record FactionInvitationEligibleCondition : NarrativeCondition;

public static class NarrativeMilestoneIds
{
    public const string StatusUsed = "tutorial.status.used";
    public const string NetworkFirstScan = "tutorial.network.first-scan";
    public const string NetworkFirstAnalysis = "tutorial.network.first-analysis";
    public const string NetworkFirstConnection = "tutorial.network.first-connection";
    public const string NetworkFirstRoot = "tutorial.network.first-root";
    public const string NetworkFirstHack = "tutorial.network.first-hack";
    public const string FilesFirstCreated = "tutorial.files.first-created";
    public const string ExpansionFirstScript = "tutorial.expansion.first-script";
    public const string ExpansionFirstBotnetNode = "tutorial.expansion.first-botnet-node";
    public const string ExpansionFirstCloudServer = "tutorial.expansion.first-cloud-server";
    public const string ActivitiesFirstStudy = "tutorial.activities.first-study";
    public const string ActivitiesFirstTraining = "tutorial.activities.first-training";
    public const string ActivitiesFirstWork = "tutorial.activities.first-work";
    public const string ActivitiesFirstCrime = "tutorial.activities.first-crime";
    public const string ExpansionFirstBackdoor = "tutorial.expansion.first-backdoor";

    public static ImmutableArray<string> All { get; } =
    [
        StatusUsed,
        NetworkFirstScan,
        NetworkFirstAnalysis,
        NetworkFirstConnection,
        NetworkFirstRoot,
        NetworkFirstHack,
        FilesFirstCreated,
        ExpansionFirstScript,
        ExpansionFirstBotnetNode,
        ExpansionFirstCloudServer,
        ActivitiesFirstStudy,
        ActivitiesFirstTraining,
        ActivitiesFirstWork,
        ActivitiesFirstCrime,
        ExpansionFirstBackdoor
    ];
}
