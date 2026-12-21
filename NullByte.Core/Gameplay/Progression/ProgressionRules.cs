using NullByte.Core.Content;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal static class ProgressionRules
{
    public const string FirstSuccessfulHackId = "rules.first-successful-hack";
    public const string FirstScanId = "rules.first-scan";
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
            EvaluateFactionInvitationsId,
            ProgressionScope.Run,
            static gameEvent => gameEvent is SkillLevelGained { Skill: "hacking" }
                or MoneyEarned
                or HackCompleted { Succeeded: true }
                or AugmentationInstalled
                or PrestigeCompleted,
            null,
            [new EvaluateFactionInvitationsEffect()],
            Repeatable: true)
    ];

    public static ProgressionRule? Find(string ruleId) =>
        All.FirstOrDefault(rule => string.Equals(rule.Id, ruleId, StringComparison.Ordinal));
}
