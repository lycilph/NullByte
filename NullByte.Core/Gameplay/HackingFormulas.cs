using NullByte.Core.Gameplay.Network;

namespace NullByte.Core.Gameplay;

/// <summary>Pure formulas for hacking skill levels, chance, amounts, durations and experience.</summary>
internal static class HackingFormulas
{
    public static int CalculateLevel(double experience, BalanceConfig balance, double skillMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(experience) || experience < 0)
            throw new ArgumentOutOfRangeException(nameof(experience), "Experience must be finite and non-negative.");
        if (!double.IsFinite(skillMultiplier) || skillMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(skillMultiplier), "Skill multiplier must be finite and positive.");

        var baseSkill = balance.SkillLogarithmMultiplier * Math.Log(experience + balance.SkillExperienceOffset)
            - balance.SkillLevelOffset;
        return Math.Max(1, (int)Math.Floor(baseSkill * skillMultiplier));
    }

    public static double CalculateExperienceForLevel(int level, BalanceConfig balance, double skillMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(level, 1);
        if (!double.IsFinite(balance.SkillLogarithmMultiplier) || balance.SkillLogarithmMultiplier <= 0)
            throw new InvalidOperationException("The skill logarithm multiplier must be finite and positive.");
        if (!double.IsFinite(skillMultiplier) || skillMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(skillMultiplier), "Skill multiplier must be finite and positive.");

        var experience = Math.Max(0, Math.Exp((level / skillMultiplier + balance.SkillLevelOffset) / balance.SkillLogarithmMultiplier)
            - balance.SkillExperienceOffset);
        while (CalculateLevel(experience, balance, skillMultiplier) < level)
            experience = Math.BitIncrement(experience);
        return experience;
    }

    public static double CalculateHackChance(
        int hackingLevel,
        double security,
        int requiredHackingLevel,
        BalanceConfig balance,
        double chanceMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(chanceMultiplier) || chanceMultiplier < 0d)
            throw new ArgumentOutOfRangeException(nameof(chanceMultiplier), "Chance multiplier must be finite and non-negative.");
        if (security >= 100)
            return 0;

        var difficulty = (100 - security) / 100;
        var effectiveSkill = Math.Max(1, balance.HackChanceSkillFactor * hackingLevel);
        var skillChance = (effectiveSkill - requiredHackingLevel) / effectiveSkill;
        return Math.Clamp(
            skillChance * difficulty * balance.HackingChanceMultiplier * balance.HackingIntelligenceBonus * chanceMultiplier,
            0,
            1);
    }

    public static double CalculateHackPercent(
        int hackingLevel,
        double security,
        int requiredHackingLevel,
        BalanceConfig balance,
        double moneyMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(moneyMultiplier) || moneyMultiplier < 0d)
            throw new ArgumentOutOfRangeException(nameof(moneyMultiplier), "Money multiplier must be finite and non-negative.");
        if (security >= 100 || hackingLevel < 1)
            return 0;

        var difficulty = (100 - security) / 100;
        var skillMultiplier = (hackingLevel - (requiredHackingLevel - 1.0)) / hackingLevel;
        return Math.Clamp(difficulty * skillMultiplier * balance.HackingMoneyMultiplier * moneyMultiplier / balance.HackBalanceFactor, 0, 1);
    }

    public static decimal CalculateHackAmount(
        int hackingLevel,
        ServerState server,
        int threads,
        BalanceConfig balance,
        double moneyMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(balance);
        if (threads < 1)
            throw new ArgumentOutOfRangeException(nameof(threads));
        if (threads > 1024)
            throw new ArgumentOutOfRangeException(nameof(threads));

        var percent = Math.Min(
            1,
            CalculateHackPercent(hackingLevel, server.Security, server.RequiredHackingLevel, balance, moneyMultiplier) * threads);
        return decimal.Round(server.Money * (decimal)percent, 2, MidpointRounding.ToZero);
    }

    public static TimeSpan CalculateHackDuration(
        int hackingLevel,
        ServerState server,
        BalanceConfig balance,
        double speedMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(balance);
        if (!double.IsFinite(speedMultiplier) || speedMultiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(speedMultiplier), "Speed multiplier must be finite and positive.");

        var difficulty = server.RequiredHackingLevel * server.Security;
        var factor = (balance.HackDifficultyFactor * difficulty + balance.HackDifficultyBase)
            / (hackingLevel + balance.HackSkillBase);
        var seconds = balance.HackTimeMultiplier * factor
            / (balance.HackingSpeedMultiplier * balance.HackingIntelligenceBonus * speedMultiplier);
        if (!double.IsFinite(seconds) || seconds <= 0)
            throw new InvalidOperationException("The calculated hack duration must be finite and positive.");
        return TimeSpan.FromSeconds(seconds);
    }

    public static double CalculateHackSecurityIncrease(int threads, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        return balance.HackSecurityIncrease * threads;
    }

    public static TimeSpan CalculateGrowDuration(
        int hackingLevel,
        ServerState server,
        BalanceConfig balance,
        double speedMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        return ScaleDuration(
            CalculateHackDuration(hackingLevel, server, balance, speedMultiplier),
            balance.GrowDurationMultiplier);
    }

    public static TimeSpan CalculateWeakenDuration(
        int hackingLevel,
        ServerState server,
        BalanceConfig balance,
        double speedMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        return ScaleDuration(
            CalculateHackDuration(hackingLevel, server, balance, speedMultiplier),
            balance.WeakenDurationMultiplier);
    }

    public static TimeSpan CalculateBackdoorDuration(
        int hackingLevel,
        ServerState server,
        BalanceConfig balance,
        double speedMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        return ScaleDuration(
            CalculateHackDuration(hackingLevel, server, balance, speedMultiplier),
            balance.BackdoorDurationMultiplier);
    }

    public static decimal CalculateGrowAmount(
        ServerState server,
        int threads,
        BalanceConfig balance,
        double growMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(server);
        ArgumentNullException.ThrowIfNull(balance);
        if (threads < 1)
            throw new ArgumentOutOfRangeException(nameof(threads));
        if (threads > 1024)
            throw new ArgumentOutOfRangeException(nameof(threads));
        if (!double.IsFinite(growMultiplier) || growMultiplier < 0d)
            throw new ArgumentOutOfRangeException(nameof(growMultiplier), "Grow multiplier must be finite and non-negative.");
        if (server.Money >= server.MaximumMoney || server.GrowthParameter <= 0d)
            return 0m;

        var security = Math.Max(server.Security, 1d);
        var adjustedLog = Math.Min(
            Math.Log(1d + balance.ServerBaseGrowthIncrement / security),
            Math.Log(balance.ServerMaximumGrowthRate));
        var growthLog = adjustedLog * (server.GrowthParameter / 100d)
            * balance.ServerGrowthMultiplier * growMultiplier * threads;
        var factor = Math.Exp(growthLog);
        var target = Math.Min(((double)server.Money + threads) * factor, (double)server.MaximumMoney);
        var added = Math.Max(0d, target - (double)server.Money);
        if (!double.IsFinite(added))
            throw new InvalidOperationException("The calculated grow amount must be finite.");
        return decimal.Round((decimal)added, 2, MidpointRounding.ToZero);
    }

    public static double CalculateGrowSecurityIncrease(int threads, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        return balance.GrowSecurityIncrease * threads;
    }

    public static double CalculateWeakenSecurityDecrease(int threads, BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        return balance.WeakenSecurityDecrease * threads;
    }

    private static TimeSpan ScaleDuration(TimeSpan duration, double multiplier)
    {
        if (!double.IsFinite(multiplier) || multiplier <= 0d)
            throw new ArgumentOutOfRangeException(nameof(multiplier), "Duration multiplier must be finite and positive.");
        var ticks = Math.Round(duration.Ticks * multiplier, MidpointRounding.AwayFromZero);
        if (!double.IsFinite(ticks) || ticks <= 0d || ticks > TimeSpan.MaxValue.Ticks)
            throw new InvalidOperationException("The scaled operation duration must be finite and positive.");
        return TimeSpan.FromTicks((long)ticks);
    }

    public static double CalculateHackExperience(
        double baseDifficulty,
        int threads,
        BalanceConfig balance,
        double experienceMultiplier = 1d)
    {
        ArgumentNullException.ThrowIfNull(balance);
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        if (!double.IsFinite(experienceMultiplier) || experienceMultiplier < 0d)
            throw new ArgumentOutOfRangeException(nameof(experienceMultiplier), "Experience multiplier must be finite and non-negative.");
        if (baseDifficulty <= 0)
            return 0;
        return (balance.BaseHackingExperience + baseDifficulty * balance.HackingExperienceDifficultyFactor)
            * balance.HackingExperienceMultiplier * threads * experienceMultiplier;
    }
}
