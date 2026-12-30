using NullByte.Core.Views;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

internal static class SkillProgress
{
    public static double Calculate(SkillView skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        var span = skill.ExperienceForNextLevel - skill.LevelStartExperience;
        return span > 0d
            ? Math.Clamp((skill.Experience - skill.LevelStartExperience) / span, 0d, 1d)
            : 0d;
    }

    public static TimeSpan? Eta(SkillView skill, double? rate)
    {
        ArgumentNullException.ThrowIfNull(skill);
        if (rate is not { } value || !double.IsFinite(value) || value <= 0d)
            return null;

        var seconds = Math.Max(0d, skill.ExperienceForNextLevel - skill.Experience) / value;
        return double.IsFinite(seconds) && seconds <= TimeSpan.MaxValue.TotalSeconds
            ? TimeSpan.FromSeconds(seconds)
            : null;
    }
}
