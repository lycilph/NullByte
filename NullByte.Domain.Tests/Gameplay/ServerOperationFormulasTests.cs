using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class ServerOperationFormulasTests
{
    [Fact]
    public void CalculateHackDuration_UsesPlayerSkillAndServerDifficulty()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var easy = CreateServer("easy", requiredLevel: 1, security: 1);
        var difficult = CreateServer("difficult", requiredLevel: 20, security: 10);

        Assert.True(formulas.CalculateHackDuration(player, difficult) > formulas.CalculateHackDuration(player, easy));
    }

    [Fact]
    public void CalculateHackDuration_HigherHackingSkill_ReducesDuration()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var server = CreateServer("target", requiredLevel: 1, security: 10);
        var before = formulas.CalculateHackDuration(player, server);
        player.Skills.AddExperience(SkillKind.Hacking, 100_000);

        Assert.True(formulas.CalculateHackDuration(player, server) < before);
    }

    [Fact]
    public void CalculateActionDurations_UseHackDurationMultipliers()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var server = CreateServer("target", 1, 1);
        var hack = formulas.CalculateHackDuration(player, server);

        Assert.Equal(TimeSpan.FromTicks((long)(hack.Ticks * balance.GrowDurationMultiplier)), formulas.CalculateGrowDuration(player, server));
        Assert.Equal(TimeSpan.FromTicks((long)(hack.Ticks * balance.WeakenDurationMultiplier)), formulas.CalculateWeakenDuration(player, server));
        Assert.Equal(TimeSpan.FromTicks((long)(hack.Ticks * balance.BackdoorDurationMultiplier)), formulas.CalculateBackdoorDuration(player, server));
    }

    private static Server CreateServer(string hostname, int requiredLevel, double security)
        => new(new ServerId(Guid.NewGuid()), hostname, 100, 1_000, 1, security, 8,
            hasRootAccess: true, baseDifficulty: requiredLevel, requiredHackingLevel: requiredLevel,
            growthParameter: 50);
}
