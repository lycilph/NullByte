using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class HackingFormulasTests
{
    [Fact]
    public void CalculateLevel_ZeroExperience_IsLevelOne()
    {
        Assert.Equal(1, HackingFormulas.CalculateLevel(0d, TestBalance.Default));
    }

    [Fact]
    public void CalculateExperienceForLevel_RoundTripsThroughCalculateLevel()
    {
        var experience = HackingFormulas.CalculateExperienceForLevel(5, TestBalance.Default);

        Assert.Equal(5, HackingFormulas.CalculateLevel(experience, TestBalance.Default));
        Assert.Equal(4, HackingFormulas.CalculateLevel(experience - 1d, TestBalance.Default));
    }

    [Fact]
    public void CalculateHackChance_HigherSecurity_ReducesChance()
    {
        var lowSecurity = HackingFormulas.CalculateHackChance(5, 2d, 1, TestBalance.Default);
        var highSecurity = HackingFormulas.CalculateHackChance(5, 50d, 1, TestBalance.Default);

        Assert.InRange(lowSecurity, 0d, 1d);
        Assert.InRange(highSecurity, 0d, 1d);
        Assert.True(highSecurity < lowSecurity);
    }

    [Fact]
    public void CalculateHackDuration_HigherHackingLevel_IsFaster()
    {
        var server = new ServerState(new ServerDefinition(new ServerId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001")), "target", 1000m, 1000m, 1d, 3d, 3d, 1, 10d, 4d));

        var slow = HackingFormulas.CalculateHackDuration(1, server, TestBalance.Default);
        var fast = HackingFormulas.CalculateHackDuration(5, server, TestBalance.Default);

        Assert.True(slow > fast);
        Assert.True(fast > TimeSpan.Zero);
    }
}
