using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace.Activities;

/// <summary>Shared one-line activity text used by the focused dialog and the stats background indicator.</summary>
internal static class ActivityDisplayFormatter
{
    public static string Heading(ActivityProgressView activity) =>
        $"{activity.Lifecycle.ToUpperInvariant()} · {activity.Kind.ToUpperInvariant()}";

    public static string Details(ActivityProgressView activity) => activity.Kind == "Crime"
        ? $"{activity.Progress:P0} of this attempt · chance {(activity.CrimeChance ?? 0):P0} · {activity.Successes}/{activity.Attempts} succeeded · ${activity.MoneyEarned:N2} earned"
        : $"{activity.Elapsed:hh\\:mm\\:ss} elapsed · ${activity.MoneyEarned:N2} net · {activity.ExperienceEarned:N2} XP";
}
