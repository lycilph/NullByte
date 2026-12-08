using NullByte.Domain.Players;

namespace NullByte.Domain.Tests.Players;

public sealed class PlayerSkillsTests
{
    [Fact]
    public void AddExperience_TracksEachSkillIndependently()
    {
        var skills = new PlayerSkills();
        skills.AddExperience(SkillKind.Hacking, 12.5);
        skills.AddExperience(SkillKind.Strength, 4);

        Assert.Equal(12.5, skills.GetExperience(SkillKind.Hacking));
        Assert.Equal(4, skills.GetExperience(SkillKind.Strength));
        Assert.Equal(0, skills.GetExperience(SkillKind.Defense));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void AddExperience_InvalidAmount_Throws(double amount)
    {
        var skills = new PlayerSkills();
        Assert.Throws<ArgumentOutOfRangeException>(() => skills.AddExperience(SkillKind.Hacking, amount));
    }

    [Fact]
    public void GetExperience_UnknownSkill_Throws()
    {
        var skills = new PlayerSkills();
        Assert.Throws<ArgumentOutOfRangeException>(() => skills.GetExperience((SkillKind)99));
    }
}
