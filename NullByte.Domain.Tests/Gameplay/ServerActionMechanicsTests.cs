using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;

namespace NullByte.Domain.Tests.Gameplay;

public sealed class ServerActionMechanicsTests
{
    [Fact]
    public void Hack_FailedAttempt_AwardsQuarterExperienceWithoutSecurityIncreaseOrTheft()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var server = CreateServer();
        var mechanics = new ServerActionMechanics(formulas, () => 0.99);
        var security = server.Security;

        var result = mechanics.Hack(player, server);

        Assert.False(result.Succeeded);
        Assert.Equal(0, result.MoneyStolen);
        Assert.Equal(security, server.Security);
        Assert.Equal(0, player.Money);
        Assert.Equal(result.ExperienceGained, player.Skills.GetExperience(SkillKind.Hacking));
        Assert.True(result.ExperienceGained > 0);
    }

    [Fact]
    public void Hack_SuccessfulAttempt_TransfersMoneyAndIncreasesSecurity()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var server = CreateServer();
        var mechanics = new ServerActionMechanics(formulas, () => 0);

        var result = mechanics.Hack(player, server);

        Assert.True(result.Succeeded);
        Assert.True(result.MoneyStolen > 0);
        Assert.Equal(result.MoneyStolen, player.Money);
        Assert.True(server.Security > 1);
        Assert.Equal(result.ExperienceGained, player.Skills.GetExperience(SkillKind.Hacking));
    }

    [Fact]
    public void GrowAndWeaken_ApplyThreadScaling()
    {
        var balance = new BalanceConfig();
        var formulas = new ServerOperationFormulas(balance, new SkillFormulas(balance));
        var player = new Player(0);
        var server = CreateServer();
        var mechanics = new ServerActionMechanics(formulas, () => 0);

        var grow = mechanics.Grow(player, server, threads: 2);
        var afterGrow = server.Security;
        var weaken = mechanics.Weaken(player, server, threads: 2);

        Assert.True(grow.MoneyGrown > 0);
        Assert.Equal(balance.GrowSecurityIncrease * 2, grow.SecurityIncrease);
        Assert.True(weaken.SecurityReduced > 0);
        Assert.True(server.Security < afterGrow);
    }

    [Fact]
    public void Backdoor_RequiresRootAndCanOnlyBeInstalledOnce()
    {
        var server = CreateServer();
        var mechanics = new ServerActionMechanics(
            new ServerOperationFormulas(new BalanceConfig(), new SkillFormulas(new BalanceConfig())),
            () => 0);

        mechanics.Backdoor(new Player(0), server);
        Assert.True(server.HasBackdoor);
        Assert.Throws<InvalidOperationException>(() => mechanics.Backdoor(new Player(0), server));
    }

    private static Server CreateServer()
        => new(new ServerId(Guid.NewGuid()), "target", 500, 1_000, 1, 1, 8,
            hasRootAccess: true, baseDifficulty: 10, requiredHackingLevel: 1, growthParameter: 50);
}
