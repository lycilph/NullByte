using NullByte.Core.Content;
using NullByte.Core.Gameplay.Operations;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Progression;

internal static class ProgressionRules
{
    public const string FirstSuccessfulHackId = "rules.first-successful-hack";

    public static ImmutableArray<ProgressionRule> All { get; } =
    [
        new ProgressionRule(
            FirstSuccessfulHackId,
            ProgressionScope.Permanent,
            static gameEvent => gameEvent is HackCompleted { Succeeded: true },
            null,
            [new LogEntryEffect(GameContent.FirstHackEntryId)])
    ];

    public static ProgressionRule? Find(string ruleId) =>
        All.FirstOrDefault(rule => string.Equals(rule.Id, ruleId, StringComparison.Ordinal));
}
