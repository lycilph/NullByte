using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Domain.Gameplay;

/// <summary>Pure calculations for server actions. No game state is mutated.</summary>
public sealed class ServerOperationFormulas
{
    private readonly BalanceConfig balance;
    private readonly SkillFormulas skills;
    private readonly AugmentationModifiers modifiers;

    public ServerOperationFormulas(BalanceConfig balance, SkillFormulas skills, AugmentationModifiers? modifiers = null)
    {
        this.balance = balance ?? throw new ArgumentNullException(nameof(balance));
        this.skills = skills ?? throw new ArgumentNullException(nameof(skills));
        this.modifiers = modifiers ?? AugmentationModifiers.Neutral;
    }

    public int GetHackingLevel(Player player)
        => skills.CalculateLevel(SkillKind.Hacking, player.Skills.GetExperience(SkillKind.Hacking));

    public double CalculateHackChance(Player player, Server server)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(server);
        if (!server.HasRootAccess || server.Security >= 100) return 0;
        var level = GetHackingLevel(player);
        var difficulty = (100 - server.Security) / 100;
        var effectiveSkill = Math.Max(1, balance.HackChanceSkillFactor * level);
        var skillChance = (effectiveSkill - server.RequiredHackingLevel) / effectiveSkill;
        return Math.Clamp(skillChance * difficulty * balance.HackingChanceMultiplier * balance.HackingIntelligenceBonus
            * modifiers.Get(AugmentationEffectKind.HackingChance), 0, 1);
    }

    public double CalculateHackPercent(Player player, Server server)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(server);
        if (server.Security >= 100) return 0;
        var level = GetHackingLevel(player);
        var difficulty = (100 - server.Security) / 100;
        var skillMultiplier = (level - (server.RequiredHackingLevel - 1.0)) / level;
        return Math.Clamp(difficulty * skillMultiplier * balance.HackingMoneyMultiplier
            * modifiers.Get(AugmentationEffectKind.HackingMoney) / balance.HackBalanceFactor, 0, 1);
    }

    public decimal CalculateHackAmount(Player player, Server server, int threads = 1)
    {
        ValidateThreads(threads);
        var percent = Math.Min(1, CalculateHackPercent(player, server) * threads);
        return decimal.Round(server.Money * (decimal)percent, 2, MidpointRounding.ToZero);
    }

    public TimeSpan CalculateHackDuration(Player player, Server server)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(server);
        var level = GetHackingLevel(player);
        var difficulty = server.RequiredHackingLevel * server.Security;
        var factor = (balance.HackDifficultyFactor * difficulty + balance.HackDifficultyBase)
            / (level + balance.HackSkillBase);
        var seconds = balance.HackTimeMultiplier * factor
            / (balance.HackingSpeedMultiplier * balance.HackingIntelligenceBonus
                * modifiers.Get(AugmentationEffectKind.HackingSpeed));
        if (!double.IsFinite(seconds) || seconds <= 0)
            throw new InvalidOperationException("The calculated hack duration must be finite and positive.");
        return TimeSpan.FromSeconds(seconds);
    }

    public TimeSpan CalculateGrowDuration(Player player, Server server)
        => ScaleDuration(CalculateHackDuration(player, server), balance.GrowDurationMultiplier);

    public TimeSpan CalculateWeakenDuration(Player player, Server server)
        => ScaleDuration(CalculateHackDuration(player, server), balance.WeakenDurationMultiplier);

    public TimeSpan CalculateBackdoorDuration(Player player, Server server)
        => ScaleDuration(CalculateHackDuration(player, server), balance.BackdoorDurationMultiplier);

    public decimal CalculateGrowthAmount(Server server, int threads = 1)
    {
        ArgumentNullException.ThrowIfNull(server);
        ValidateThreads(threads);
        if (server.Money >= server.MaximumMoney || server.GrowthParameter <= 0) return 0;
        var adjustedLog = Math.Min(
            Math.Log(1 + balance.ServerBaseGrowthIncrement / server.Security),
            Math.Log(balance.ServerMaximumGrowthRate));
        var growthLog = adjustedLog * (server.GrowthParameter / 100)
            * balance.ServerGrowthMultiplier * modifiers.Get(AugmentationEffectKind.HackingGrow) * threads;
        var factor = Math.Exp(growthLog);
        var target = Math.Min((double)(server.Money + threads) * factor, (double)server.MaximumMoney);
        return Math.Max(0, (decimal)target - server.Money);
    }

    public double CalculateHackSecurityIncrease(int threads = 1)
        => balance.HackSecurityIncrease * ValidateAndReturnThreads(threads);

    public double CalculateGrowSecurityIncrease(int threads = 1)
        => balance.GrowSecurityIncrease * ValidateAndReturnThreads(threads);

    public double CalculateWeakenSecurityDecrease(int threads = 1)
        => balance.WeakenSecurityDecrease * ValidateAndReturnThreads(threads);

    public double CalculateHackingExperience(Server server, int threads = 1)
    {
        ArgumentNullException.ThrowIfNull(server);
        ValidateThreads(threads);
        return server.BaseDifficulty <= 0 ? 0
            : (balance.BaseHackingExperience + server.BaseDifficulty * balance.HackingExperienceDifficultyFactor)
                * balance.HackingExperienceMultiplier * skills.ApplyExperienceModifier(SkillKind.Hacking, threads);
    }

    public double FailedHackExperienceFactor => balance.FailedHackExperienceFactor;

    private static TimeSpan ScaleDuration(TimeSpan duration, double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier < 0)
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        return TimeSpan.FromTicks(checked((long)(duration.Ticks * multiplier)));
    }

    private static int ValidateAndReturnThreads(int threads) { ValidateThreads(threads); return threads; }
    private static void ValidateThreads(int threads)
    {
        if (threads < 1) throw new ArgumentOutOfRangeException(nameof(threads));
    }
}
