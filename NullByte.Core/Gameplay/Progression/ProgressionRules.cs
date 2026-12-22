using NullByte.Core.Content;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal static class ProgressionRules
{
    public const string FirstSuccessfulHackId = "rules.first-successful-hack";
    public const string FirstScanId = "rules.first-scan";
    public const string ReadHardwareAdvertId = "rules.read-hardware-advert";
    public const string HardwarePurchasedId = "rules.hardware-purchased";
    public const string BootstrapLogId = "rules.bootstrap-log";
    public const string EvaluateFactionInvitationsId = "rules.evaluate-faction-invitations";

    public static ImmutableArray<ProgressionRule> All { get; } =
    [
        new ProgressionRule(
            FirstSuccessfulHackId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is HackCompleted { Succeeded: true },
            null,
            [new LogEntryEffect(GameContent.FirstHackEntryId)]),
        new ProgressionRule(
            FirstScanId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is ServersDiscovered,
            null,
            [new GrantUnlockEffect(UnlockIds.RemoteConnect),
             new LogEntryEffect(GameContent.FirstScanEntryId)]),
        new ProgressionRule(
            ReadHardwareAdvertId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is FileRead file &&
                string.Equals(file.Hostname, GameContent.HardwareAdvertHostname, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(file.Path, GameContent.HardwareAdvertPath, StringComparison.OrdinalIgnoreCase),
            null,
            [new GrantUnlockEffect(UnlockIds.HardwareCommand),
             new LogEntryEffect(GameContent.HardwareAdvertEntryId)]),
        new ProgressionRule(
            HardwarePurchasedId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is HardwarePurchased hardware,
            null,
            [new LogEntryEffect(GameContent.HardwarePurchasedEntryId)]),
        new ProgressionRule(
            BootstrapLogId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is FileRead file &&
                string.Equals(file.Hostname, GameContent.BootstrapLogHostname, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(file.Path, GameContent.BootstrapLogPath, StringComparison.OrdinalIgnoreCase),
            static state => state.Player.HasDiscovered("n00dles"),
            [new RecordDiscoveryEffect(GameContent.BootstrapDiscoveryId),
             new QueueDialogueSceneEffect(GameContent.BootstrapDialogueId),
             new GrantUnlockEffect(UnlockIds.DialogueCommand)]),
        new ProgressionRule(
            EvaluateFactionInvitationsId,
            ProgressionScope.Run,
            static gameEvent => gameEvent is SkillLevelGained
                or MoneyEarned
                or HackCompleted { Succeeded: true }
                or AugmentationInstalled
                or PrestigeCompleted
                or CompanyHired
                or CompanyPromoted
                or CrimeCompleted,
            null,
            [new EvaluateFactionInvitationsEffect()],
            Repeatable: true)
    ];

    public static ProgressionRule? Find(string ruleId) =>
        All.FirstOrDefault(rule => string.Equals(rule.Id, ruleId, StringComparison.Ordinal));
}
