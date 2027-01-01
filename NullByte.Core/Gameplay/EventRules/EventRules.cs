using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.EventRules;

/// <summary>
/// Transitional built-in definitions retained until the checked-in pack migrates to event-rules.json.
/// </summary>
public static class EventRules
{
    public const string ReadHardwareAdvertId = "rules.read-hardware-advert";
    public const string HardwarePurchasedId = "rules.hardware-purchased";
    public const string EvaluateFactionInvitationsId = "rules.evaluate-faction-invitations";

    public const string HostControlsEntryId = "system.host-controls";
    public const string NetworkDiscoveredEntryId = "system.network-discovered";
    public const string NetworkAnalyzedEntryId = "system.network-analyzed";
    public const string NetworkConnectedEntryId = "system.network-connected";
    public const string RootAccessEntryId = "system.root-access";
    public const string FirstExternalActionEntryId = "system.first-external-action";
    public const string BackdoorInstalledEntryId = "system.backdoor-installed";
    public const string CloudServerPurchasedEntryId = "system.cloud-server-purchased";
    public const string FileCreatedEntryId = "system.file-created";
    public const string BotnetNodePurchasedEntryId = "system.botnet-node-purchased";
    public const string ActivityStartedEntryId = "system.activity-started";
    public const string CrimeCompletedEntryId = "system.crime-completed";
    public const string ScriptStartedEntryId = "system.script-started";

    public static ImmutableArray<EventRuleDefinition> All { get; } =
    [
        Milestone(
            NarrativeMilestoneIds.StatusUsed,
            [Trigger("StatusInspected")],
            UnlockIds.HostControls,
            UnlockIds.NetworkScan,
            UnlockIds.PlayerProfile),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstScan,
            [Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0)))],
            UnlockIds.NetworkAnalyze),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstAnalysis,
            [Trigger("AnalyzeCompleted")],
            UnlockIds.NetworkConnect,
            UnlockIds.NetworkInspect),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstConnection,
            [Trigger("ServerConnected")],
            UnlockIds.ServerRootAccess),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstRoot,
            [Trigger("RootAccessGranted")],
            UnlockIds.ServerOperations,
            UnlockIds.ServerBackdoor),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstHack,
            [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))],
            UnlockIds.FilesNavigation,
            UnlockIds.FilesRead,
            UnlockIds.FilesManage),
        Milestone(
            NarrativeMilestoneIds.FilesFirstCreated,
            [Trigger("FileCreated", Filter("isDirectory", RuleFilterOperator.Equals, Boolean(false)))],
            UnlockIds.ScriptsExecute),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstScript,
            [Trigger("ScriptStarted")],
            UnlockIds.ScriptsInspect,
            UnlockIds.ScriptsControl,
            UnlockIds.BotnetInspect,
            UnlockIds.BotnetPurchase,
            UnlockIds.BotnetUpgrade,
            UnlockIds.ActivitiesLearn,
            UnlockIds.ActivitiesWork,
            UnlockIds.ActivitiesCrime,
            UnlockIds.ActivitiesManage,
            UnlockIds.SystemDialog),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstBotnetNode,
            [Trigger("BotnetNodePurchased")],
            UnlockIds.CloudInspect,
            UnlockIds.CloudPurchase,
            UnlockIds.CloudManage),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstCloudServer,
            [Trigger("CloudServerPurchased")]),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstStudy,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("study")))]),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstTraining,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("training")))]),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstWork,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("companyWork")))]),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstCrime,
            [Trigger("CrimeCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstBackdoor,
            [Trigger("BackdoorCompleted")],
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect,
            UnlockIds.AugmentationsPurchase,
            UnlockIds.PrestigeInstall),

        NarrativeEvent(
            HostControlsEntryId,
            [Trigger("StatusInspected")]),
        NarrativeEvent(
            NetworkDiscoveredEntryId,
            [Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0)))]),
        NarrativeEvent(
            NetworkAnalyzedEntryId,
            [Trigger("AnalyzeCompleted")]),
        NarrativeEvent(
            NetworkConnectedEntryId,
            [Trigger("ServerConnected")]),
        NarrativeEvent(
            RootAccessEntryId,
            [Trigger("RootAccessGranted")]),
        NarrativeEvent(
            FirstExternalActionEntryId,
            [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        NarrativeEvent(
            BackdoorInstalledEntryId,
            [Trigger("BackdoorCompleted")]),
        NarrativeEvent(
            CloudServerPurchasedEntryId,
            [Trigger("CloudServerPurchased")]),
        NarrativeEvent(
            FileCreatedEntryId,
            [Trigger("FileCreated", Filter("isDirectory", RuleFilterOperator.Equals, Boolean(false)))]),
        NarrativeEvent(
            BotnetNodePurchasedEntryId,
            [Trigger("BotnetNodePurchased")]),
        NarrativeEvent(
            ActivityStartedEntryId,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.In, values: [
                String("study"),
                String("training"),
                String("companyWork")
            ]))]),
        NarrativeEvent(
            CrimeCompletedEntryId,
            [Trigger("CrimeCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        NarrativeEvent(
            ScriptStartedEntryId,
            [Trigger("ScriptStarted")]),

        new EventRuleDefinition(
            ReadHardwareAdvertId,
            Milestone: false,
            Triggers:
            [
                Trigger(
                    "FileRead",
                    Filter(
                        "hostname",
                        RuleFilterOperator.Equals,
                        String(GameContent.HardwareAdvertHostname),
                        comparison: RuleStringComparison.OrdinalIgnoreCase),
                    Filter(
                        "path",
                        RuleFilterOperator.Equals,
                        String(GameContent.HardwareAdvertPath),
                        comparison: RuleStringComparison.OrdinalIgnoreCase))
            ],
            Requirements: null,
            Effects:
            [
                new GrantUnlockEffect(UnlockIds.HardwareCommand),
                new LogEntryEffect(GameContent.HardwareAdvertEntryId)
            ],
            Lifetime.Permanent),
        new EventRuleDefinition(
            HardwarePurchasedId,
            Milestone: false,
            Triggers: [Trigger("HardwarePurchased")],
            Requirements: null,
            Effects: [new LogEntryEffect(GameContent.HardwarePurchasedEntryId)],
            Lifetime.Permanent),
        new EventRuleDefinition(
            EvaluateFactionInvitationsId,
            Milestone: false,
            Triggers:
            [
                Trigger("SkillLevelGained"),
                Trigger("MoneyEarned"),
                Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true))),
                Trigger("AugmentationInstalled"),
                Trigger("PrestigeCompleted"),
                Trigger("CompanyHired"),
                Trigger("CompanyPromoted"),
                Trigger("CrimeCompleted")
            ],
            Requirements: new FactionInvitationEligibleCondition(),
            Effects: [new EvaluateFactionInvitationsEffect()],
            Lifetime.Run,
            Repeatable: true)
    ];

    private static EventRuleDefinition Milestone(
        string id,
        ImmutableArray<EventTriggerDefinition> triggers,
        params string[] grantedUnlocks) =>
        new(
            id,
            Milestone: true,
            triggers,
            Requirements: null,
            Effects: [.. grantedUnlocks.Select(unlockId => (RuleEffect)new GrantUnlockEffect(unlockId))],
            Lifetime.Run,
            TutorialOnly: true);

    private static EventRuleDefinition NarrativeEvent(
        string entryId,
        ImmutableArray<EventTriggerDefinition> triggers) =>
        new(
            entryId,
            Milestone: false,
            triggers,
            Requirements: null,
            Effects: [new LogEntryEffect(entryId)],
            Lifetime.Run,
            TutorialOnly: true);

    private static EventTriggerDefinition Trigger(
        string eventId,
        params EventFilterDefinition[] filters) =>
        new(eventId, [.. filters]);

    private static EventFilterDefinition Filter(
        string property,
        RuleFilterOperator @operator,
        RuleFilterValue value,
        RuleStringComparison? comparison = null) =>
        new(property, @operator, value, Comparison: comparison);

    private static EventFilterDefinition Filter(
        string property,
        RuleFilterOperator @operator,
        ImmutableArray<RuleFilterValue> values) =>
        new(property, @operator, Value: null, values);

    private static RuleFilterValue Boolean(bool value) => new RuleBooleanFilterValue(value);

    private static RuleFilterValue Number(decimal value) => new RuleNumberFilterValue(value);

    private static RuleFilterValue String(string value) => new RuleStringFilterValue(value);
}
