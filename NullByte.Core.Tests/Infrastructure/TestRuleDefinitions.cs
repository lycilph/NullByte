using NullByte.Core.Content;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.EventRules;
using System.Collections.Immutable;

namespace NullByte.Core.Tests.Infrastructure;

/// <summary>
/// Legacy rule definitions retained as shared test data after production rules moved to event-rules.json.
/// </summary>
internal static class TestRuleDefinitions
{
    public static ImmutableArray<EventRuleDefinition> All { get; } =
    [
        Milestone(
            TestRuleIds.StatusUsed,
            [Trigger("StatusInspected")],
            UnlockIds.HostControls,
            UnlockIds.NetworkScan,
            UnlockIds.PlayerProfile),
        Milestone(
            TestRuleIds.NetworkFirstScan,
            [Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0)))],
            UnlockIds.NetworkAnalyze),
        Milestone(
            TestRuleIds.NetworkFirstAnalysis,
            [Trigger("AnalyzeCompleted")],
            UnlockIds.NetworkConnect,
            UnlockIds.NetworkInspect),
        Milestone(
            TestRuleIds.NetworkFirstConnection,
            [Trigger("ServerConnected")],
            UnlockIds.ServerRootAccess),
        Milestone(
            TestRuleIds.NetworkFirstRoot,
            [Trigger("RootAccessGranted")],
            UnlockIds.ServerOperations,
            UnlockIds.ServerBackdoor),
        Milestone(
            TestRuleIds.NetworkFirstHack,
            [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))],
            UnlockIds.FilesNavigation,
            UnlockIds.FilesRead,
            UnlockIds.FilesManage),
        Milestone(
            TestRuleIds.FilesFirstCreated,
            [Trigger("FileCreated", Filter("isDirectory", RuleFilterOperator.Equals, Boolean(false)))],
            UnlockIds.ScriptsExecute),
        Milestone(
            TestRuleIds.ExpansionFirstScript,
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
            TestRuleIds.ExpansionFirstBotnetNode,
            [Trigger("BotnetNodePurchased")],
            UnlockIds.CloudInspect,
            UnlockIds.CloudPurchase,
            UnlockIds.CloudManage),
        Milestone(
            TestRuleIds.ExpansionFirstCloudServer,
            [Trigger("CloudServerPurchased")]),
        Milestone(
            TestRuleIds.ActivitiesFirstStudy,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("study")))]),
        Milestone(
            TestRuleIds.ActivitiesFirstTraining,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("training")))]),
        Milestone(
            TestRuleIds.ActivitiesFirstWork,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.Equals, String("companyWork")))]),
        Milestone(
            TestRuleIds.ActivitiesFirstCrime,
            [Trigger("CrimeCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        Milestone(
            TestRuleIds.ExpansionFirstBackdoor,
            [Trigger("BackdoorCompleted")],
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect,
            UnlockIds.AugmentationsPurchase,
            UnlockIds.PrestigeInstall),

        NarrativeEvent(
            TestRuleIds.HostControlsEntryId,
            [Trigger("StatusInspected")]),
        NarrativeEvent(
            TestRuleIds.NetworkDiscoveredEntryId,
            [Trigger("ServersDiscovered", Filter("servers.length", RuleFilterOperator.GreaterThan, Number(0)))]),
        NarrativeEvent(
            TestRuleIds.NetworkAnalyzedEntryId,
            [Trigger("AnalyzeCompleted")]),
        NarrativeEvent(
            TestRuleIds.NetworkConnectedEntryId,
            [Trigger("ServerConnected")]),
        NarrativeEvent(
            TestRuleIds.RootAccessEntryId,
            [Trigger("RootAccessGranted")]),
        NarrativeEvent(
            TestRuleIds.FirstExternalActionEntryId,
            [Trigger("HackCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        NarrativeEvent(
            TestRuleIds.BackdoorInstalledEntryId,
            [Trigger("BackdoorCompleted")]),
        NarrativeEvent(
            TestRuleIds.CloudServerPurchasedEntryId,
            [Trigger("CloudServerPurchased")]),
        NarrativeEvent(
            TestRuleIds.FileCreatedEntryId,
            [Trigger("FileCreated", Filter("isDirectory", RuleFilterOperator.Equals, Boolean(false)))]),
        NarrativeEvent(
            TestRuleIds.BotnetNodePurchasedEntryId,
            [Trigger("BotnetNodePurchased")]),
        NarrativeEvent(
            TestRuleIds.ActivityStartedEntryId,
            [Trigger("ActivityStarted", Filter("target", RuleFilterOperator.In, values: [
                String("study"),
                String("training"),
                String("companyWork")
            ]))]),
        NarrativeEvent(
            TestRuleIds.CrimeCompletedEntryId,
            [Trigger("CrimeCompleted", Filter("succeeded", RuleFilterOperator.Equals, Boolean(true)))]),
        NarrativeEvent(
            TestRuleIds.ScriptStartedEntryId,
            [Trigger("ScriptStarted")]),

        new EventRuleDefinition(
            TestRuleIds.ReadHardwareAdvertId,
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
            TestRuleIds.HardwarePurchasedId,
            Milestone: false,
            Triggers: [Trigger("HardwarePurchased")],
            Requirements: null,
            Effects: [new LogEntryEffect(GameContent.HardwarePurchasedEntryId)],
            Lifetime.Permanent),
        new EventRuleDefinition(
            TestRuleIds.EvaluateFactionInvitationsId,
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
