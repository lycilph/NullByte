using NullByte.Domain.Gameplay;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class ActivityFormulasTests
{
    [Fact]
    public void FactionWorkSkills_HackingWork_TrainsOnlyHacking()
    {
        var skills = ActivityFormulas.FactionWorkSkills(FactionWorkKind.Hacking);

        Assert.Equal([SkillKind.Hacking], skills);
    }

    [Theory]
    [InlineData(FactionWorkKind.Field)]
    [InlineData(FactionWorkKind.Security)]
    public void FactionWorkSkills_FieldAndSecurityWork_TrainEverySkill(FactionWorkKind kind)
    {
        var skills = ActivityFormulas.FactionWorkSkills(kind);

        Assert.Equivalent(Enum.GetValues<SkillKind>(), skills);
    }

    [Fact]
    public void FactionWorkSkills_UndefinedKind_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => ActivityFormulas.FactionWorkSkills((FactionWorkKind)999));
    }
}
