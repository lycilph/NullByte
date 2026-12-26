using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Scripting;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.EventRules;

internal static class EventRules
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

    public static ImmutableArray<EventRule> All { get; } =
    [
        Milestone(
            NarrativeMilestoneIds.StatusUsed,
            static gameEvent => gameEvent is StatusInspected,
            UnlockIds.HostControls,
            UnlockIds.NetworkScan,
            UnlockIds.PlayerProfile),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstScan,
            static gameEvent => gameEvent is ServersDiscovered { Servers.Length: > 0 },
            UnlockIds.NetworkAnalyze),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstAnalysis,
            static gameEvent => gameEvent is AnalyzeCompleted,
            UnlockIds.NetworkConnect,
            UnlockIds.NetworkInspect),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstConnection,
            static gameEvent => gameEvent is ServerConnected,
            UnlockIds.ServerRootAccess),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstRoot,
            static gameEvent => gameEvent is RootAccessGranted,
            UnlockIds.ServerOperations,
            UnlockIds.ServerBackdoor),
        Milestone(
            NarrativeMilestoneIds.NetworkFirstHack,
            static gameEvent => gameEvent is HackCompleted { Succeeded: true },
            UnlockIds.FilesNavigation,
            UnlockIds.FilesRead,
            UnlockIds.FilesManage),
        Milestone(
            NarrativeMilestoneIds.FilesFirstCreated,
            static gameEvent => gameEvent is FileCreated { IsDirectory: false },
            UnlockIds.ScriptsExecute),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstScript,
            static gameEvent => gameEvent is ScriptStarted,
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
            static gameEvent => gameEvent is Botnet.BotnetNodePurchased,
            UnlockIds.CloudInspect,
            UnlockIds.CloudPurchase,
            UnlockIds.CloudManage),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstCloudServer,
            static gameEvent => gameEvent is CloudServers.CloudServerPurchased),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstStudy,
            static gameEvent => gameEvent is ActivityStarted { Target: ActivityTarget.Study }),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstTraining,
            static gameEvent => gameEvent is ActivityStarted { Target: ActivityTarget.Training }),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstWork,
            static gameEvent => gameEvent is ActivityStarted { Target: ActivityTarget.CompanyWork }),
        Milestone(
            NarrativeMilestoneIds.ActivitiesFirstCrime,
            static gameEvent => gameEvent is CrimeCompleted { Succeeded: true }),
        Milestone(
            NarrativeMilestoneIds.ExpansionFirstBackdoor,
            static gameEvent => gameEvent is BackdoorCompleted,
            UnlockIds.FactionsInspect,
            UnlockIds.FactionsManage,
            UnlockIds.AugmentationsInspect,
            UnlockIds.AugmentationsPurchase,
            UnlockIds.PrestigeInstall),

        NarrativeEvent(
            HostControlsEntryId,
            static gameEvent => gameEvent is StatusInspected),
        NarrativeEvent(
            NetworkDiscoveredEntryId,
            static gameEvent => gameEvent is ServersDiscovered { Servers.Length: > 0 }),
        NarrativeEvent(
            NetworkAnalyzedEntryId,
            static gameEvent => gameEvent is AnalyzeCompleted),
        NarrativeEvent(
            NetworkConnectedEntryId,
            static gameEvent => gameEvent is ServerConnected),
        NarrativeEvent(
            RootAccessEntryId,
            static gameEvent => gameEvent is RootAccessGranted),
        NarrativeEvent(
            FirstExternalActionEntryId,
            static gameEvent => gameEvent is HackCompleted { Succeeded: true }),
        NarrativeEvent(
            BackdoorInstalledEntryId,
            static gameEvent => gameEvent is BackdoorCompleted),
        NarrativeEvent(
            CloudServerPurchasedEntryId,
            static gameEvent => gameEvent is CloudServers.CloudServerPurchased),
        NarrativeEvent(
            FileCreatedEntryId,
            static gameEvent => gameEvent is FileCreated { IsDirectory: false }),
        NarrativeEvent(
            BotnetNodePurchasedEntryId,
            static gameEvent => gameEvent is Botnet.BotnetNodePurchased),
        NarrativeEvent(
            ActivityStartedEntryId,
            static gameEvent => gameEvent is ActivityStarted
            {
                Target: ActivityTarget.Study or ActivityTarget.Training or ActivityTarget.CompanyWork
            }),
        NarrativeEvent(
            CrimeCompletedEntryId,
            static gameEvent => gameEvent is CrimeCompleted { Succeeded: true }),
        NarrativeEvent(
            ScriptStartedEntryId,
            static gameEvent => gameEvent is ScriptStarted),

        new EventRule(
            ReadHardwareAdvertId,
            Lifetime.Permanent,
            static gameEvent => gameEvent is FileRead file &&
                string.Equals(file.Hostname, GameContent.HardwareAdvertHostname, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(file.Path, GameContent.HardwareAdvertPath, StringComparison.OrdinalIgnoreCase),
            [new GrantUnlockEffect(UnlockIds.HardwareCommand),
             new LogEntryEffect(GameContent.HardwareAdvertEntryId)]),
        new EventRule(
            HardwarePurchasedId,
            Lifetime.Permanent,
            static gameEvent => gameEvent is HardwarePurchased,
            [new LogEntryEffect(GameContent.HardwarePurchasedEntryId)]),
        new EventRule(
            EvaluateFactionInvitationsId,
            Lifetime.Run,
            static gameEvent => gameEvent is SkillLevelGained
                or MoneyEarned
                or HackCompleted { Succeeded: true }
                or AugmentationInstalled
                or PrestigeCompleted
                or CompanyHired
                or CompanyPromoted
                or CrimeCompleted,
            [new EvaluateFactionInvitationsEffect()],
            Repeatable: true)
    ];

    public static EventRule? Find(string ruleId) =>
        All.FirstOrDefault(rule => string.Equals(rule.Id, ruleId, StringComparison.Ordinal));

    private static EventRule Milestone(
        string id,
        Func<GameEvent, bool> matches,
        params string[] grantedUnlocks) =>
        new(
            id,
            Lifetime.Run,
            matches,
            grantedUnlocks.Select(unlockId => (RuleEffect)new GrantUnlockEffect(unlockId)).ToImmutableArray(),
            TutorialOnly: true);

    private static EventRule NarrativeEvent(string entryId, Func<GameEvent, bool> matches) =>
        new(
            entryId,
            Lifetime.Run,
            matches,
            [new LogEntryEffect(entryId)],
            TutorialOnly: true);
}
