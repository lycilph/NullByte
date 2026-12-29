using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public sealed partial class EnhancedSkillViewModel : ObservableObject
{
    public EnhancedSkillViewModel(string skillId)
    {
        ArgumentNullException.ThrowIfNull(skillId);
        Id = skillId;
        DisplayName = SkillIds.GetDisplayName(skillId);
    }

    public string Id { get; }

    public string DisplayName { get; }

    [ObservableProperty]
    public partial int Level { get; set; } = 1;

    [ObservableProperty]
    public partial double Experience { get; set; }

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string LevelDisplay { get; set; } = "Level 1 · 0.0 XP";

    [ObservableProperty]
    public partial string ProgressDescription { get; set; } = string.Empty;

    internal void Update(SkillView skill)
    {
        ArgumentNullException.ThrowIfNull(skill);
        Level = skill.Level;
        Experience = skill.Experience;
        var span = skill.ExperienceForNextLevel - skill.LevelStartExperience;
        var hasRange = span > 0d;
        Progress = hasRange
            ? Math.Clamp((skill.Experience - skill.LevelStartExperience) / span, 0d, 1d)
            : 0d;
        LevelDisplay = string.Create(
            CultureInfo.InvariantCulture,
            $"Level {skill.Level} · {skill.Experience:0.0} XP");
        if (hasRange)
        {
            var remaining = Math.Max(0d, skill.ExperienceForNextLevel - skill.Experience);
            ProgressDescription = string.Create(
                CultureInfo.InvariantCulture,
                $"{Progress * 100d:0}% to level {skill.Level + 1} · {remaining:0.0} XP remaining");
        }
        else
        {
            ProgressDescription = string.Empty;
        }
    }
}
