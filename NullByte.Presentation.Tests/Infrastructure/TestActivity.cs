using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Infrastructure;

internal static class TestActivity
{
    public static ActivityView View(
        ActivityTarget target,
        ActivityLabelView label,
        ActivityMode mode = ActivityMode.Focused,
        TimeSpan? elapsed = null,
        decimal moneySpent = 0m,
        decimal moneyEarned = 0m,
        double factionReputationGained = 0d,
        double companyReputationGained = 0d,
        ImmutableDictionary<string, double>? experienceGained = null,
        int attempts = 0,
        int successes = 0) =>
        new(
            target,
            label,
            mode,
            elapsed ?? TimeSpan.Zero,
            moneySpent,
            moneyEarned,
            factionReputationGained,
            companyReputationGained,
            experienceGained ?? ImmutableDictionary<string, double>.Empty,
            attempts,
            successes);
}
