using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Presentation.Shared.Activities;

internal static class ActivityDisplay
{
    public static string Heading(ActivityTarget target, ActivityMode mode) =>
        $"{ModeLabel(mode).ToUpperInvariant()} · {KindLabel(target)}";

    private static string KindLabel(ActivityTarget target) => target switch
    {
        ActivityTarget.FactionWork => "FACTION WORK",
        ActivityTarget.CompanyWork => "COMPANY WORK",
        ActivityTarget.Crime => "CRIME",
        ActivityTarget.Study => "STUDY",
        ActivityTarget.Training => "TRAINING",
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string ModeLabel(ActivityMode mode) =>
        mode == ActivityMode.Focused ? "Focused" : "Background";

    public static string Label(ActivityView activity) => activity.Target switch
    {
        ActivityTarget.FactionWork => FactionWorkLabel(activity.Label),
        ActivityTarget.CompanyWork => CompanyWorkLabel(activity.Label),
        ActivityTarget.Crime => CrimeLabel(activity.Label),
        ActivityTarget.Study => StudyLabel(activity.Label),
        ActivityTarget.Training => StudyLabel(activity.Label),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string StudyLabel(ActivityLabelView label) =>
        label.Name.Length > 0 && label.Detail.Length > 0
            ? $"{label.Name} at {label.Detail}"
            : label.Name;

    public static string FactionWorkLabel(ActivityLabelView label) =>
        label.Detail.Length > 0
            ? $"{label.Detail} work for {label.Name}"
            : $"Hacking work for {label.Name}";

    public static string CompanyWorkLabel(ActivityLabelView label) =>
        label.Detail.Length > 0 && label.Name.Length > 0
            ? $"{label.Detail} at {label.Name}"
            : label.Name.Length > 0 ? label.Name : label.Detail;

    public static string CrimeLabel(ActivityLabelView label) => label.Name;

    public static string Details(ActivityView activity) => activity.Target switch
    {
        ActivityTarget.FactionWork => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · {activity.FactionReputationGained:0.##} reputation · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.CompanyWork => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneyEarned:N2} earned · {activity.CompanyReputationGained:0.##} reputation · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Crime => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneyEarned:N2} earned · {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Study or ActivityTarget.Training => string.Create(
            CultureInfo.InvariantCulture,
            $"{Elapsed(activity.Elapsed)} elapsed · ${activity.MoneySpent:N2} tuition · {FormatExperience(activity.ExperienceGained)}"),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string TerminalDetails(ActivityView activity) => activity.Target switch
    {
        ActivityTarget.FactionWork => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Reputation: {activity.FactionReputationGained:0.##} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.CompanyWork => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Earned: ${activity.MoneyEarned:N2} | Company reputation: {activity.CompanyReputationGained:0.##} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Crime => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Earned: ${activity.MoneyEarned:N2} | {FormatExperience(activity.ExperienceGained)}"),
        ActivityTarget.Study or ActivityTarget.Training => string.Create(
            CultureInfo.InvariantCulture,
            $"Elapsed: {Elapsed(activity.Elapsed)} | Tuition: ${activity.MoneySpent:N2} | {FormatExperience(activity.ExperienceGained)}"),
        _ => throw new InvalidOperationException("Unknown activity target.")
    };

    public static string FormatExperience(ImmutableDictionary<string, double> experience) =>
        FormatSkillAmounts(experience, "XP", "0 XP");

    public static string FormatRates(ImmutableDictionary<string, double> rates) =>
        FormatSkillAmounts(rates, "XP/s", "0 XP/s");

    private static string FormatSkillAmounts(
        ImmutableDictionary<string, double> values,
        string unit,
        string emptyText)
    {
        if (values is null || values.Count == 0)
            return emptyText;

        var ordered = SkillIds.All
            .Concat(values.Keys.Where(skillId => !SkillIds.All.Contains(skillId)))
            .Distinct(StringComparer.Ordinal)
            .Where(values.ContainsKey)
            .Select(skillId => string.Create(
                CultureInfo.InvariantCulture,
                $"{values[skillId]:0.##} {SkillIds.GetDisplayName(skillId)} {unit}"));
        return string.Join(", ", ordered);
    }

    public static string Elapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
