using NullByte.Core.Views;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityProjection
{
    public static ActivityView? Create(ActivityState state) =>
        state.Target is not { } target
            ? null
            : new ActivityView(
                target,
                state.Mode,
                state.Elapsed,
                state.MoneySpent,
                state.MoneyEarned,
                state.FactionReputationGained,
                state.CompanyReputationGained,
                state.ExperienceGained);
}
