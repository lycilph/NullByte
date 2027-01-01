using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class TestRuleIds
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

    public static readonly ImmutableArray<string> All =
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
