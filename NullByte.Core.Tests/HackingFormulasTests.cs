using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Tests;

public sealed class HackingFormulasTests
{
    [Fact]
    public void CalculateLevel_ZeroExperience_IsLevelOne()
    {
        Assert.Equal(1, HackingFormulas.CalculateLevel(0d, BalanceConfig.Default));
    }

    [Fact]
    public void CalculateExperienceForLevel_RoundTripsThroughCalculateLevel()
    {
        var experience = HackingFormulas.CalculateExperienceForLevel(5, BalanceConfig.Default);

        Assert.Equal(5, HackingFormulas.CalculateLevel(experience, BalanceConfig.Default));
        Assert.Equal(4, HackingFormulas.CalculateLevel(experience - 1d, BalanceConfig.Default));
    }

    [Fact]
    public void CalculateHackChance_HigherSecurity_ReducesChance()
    {
        var lowSecurity = HackingFormulas.CalculateHackChance(5, 2d, 1, BalanceConfig.Default);
        var highSecurity = HackingFormulas.CalculateHackChance(5, 50d, 1, BalanceConfig.Default);

        Assert.InRange(lowSecurity, 0d, 1d);
        Assert.InRange(highSecurity, 0d, 1d);
        Assert.True(highSecurity < lowSecurity);
    }

    [Fact]
    public void CalculateHackDuration_HigherHackingLevel_IsFaster()
    {
        var server = new ServerState(new ServerDefinition("target", 1000m, 1000m, 1d, 3d, 3d, 1, 10d, 4d));

        var slow = HackingFormulas.CalculateHackDuration(1, server, BalanceConfig.Default);
        var fast = HackingFormulas.CalculateHackDuration(5, server, BalanceConfig.Default);

        Assert.True(slow > fast);
        Assert.True(fast > TimeSpan.Zero);
    }
}
