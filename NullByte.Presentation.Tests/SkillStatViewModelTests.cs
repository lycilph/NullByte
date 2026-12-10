using System.Globalization;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class SkillStatViewModelTests
{
    [Fact]
    public void Update_WithExperienceBetweenThresholds_CalculatesProgressAndRemainingExperience()
    {
        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            var skill = new SkillStatViewModel("Hacking");

            skill.Update(4, 1_250, new SkillThresholdView("Hacking", 4, 1_000, 1_800));

            Assert.Equal(4, skill.Level);
            Assert.Equal(1_250, skill.CurrentExperience);
            Assert.Equal(1_800, skill.NextLevelExperience);
            Assert.Equal(550, skill.RemainingExperience);
            Assert.Equal(0.3125, skill.Progress, 5);
            Assert.Contains("Current experience: 1,250 XP", skill.Tooltip);
            Assert.Contains("Experience needed for next level: 1,800 XP", skill.Tooltip);
            Assert.Contains("Remaining: 550 XP", skill.Tooltip);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Update_WhenExperienceReachesNextLevel_ClampsProgressToComplete()
    {
        var skill = new SkillStatViewModel("Hacking");

        skill.Update(4, 1_800, new SkillThresholdView("Hacking", 4, 1_000, 1_800));

        Assert.Equal(0, skill.RemainingExperience);
        Assert.Equal(1, skill.Progress);
    }

    [Fact]
    public void Update_WhenThresholdDoesNotMatchCurrentLevel_DoesNotUseStaleThreshold()
    {
        var skill = new SkillStatViewModel("Hacking");

        skill.Update(5, 1_800, new SkillThresholdView("Hacking", 4, 1_000, 1_800));

        Assert.Equal(5, skill.Level);
        Assert.Equal(0, skill.NextLevelExperience);
        Assert.Equal(0, skill.RemainingExperience);
        Assert.Equal(0, skill.Progress);
    }
}
