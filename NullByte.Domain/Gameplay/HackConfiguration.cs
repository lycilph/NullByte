namespace NullByte.Domain.Gameplay;

/// <summary>
/// Tunable values for the first, deliberately simple hack implementation.
/// </summary>
public sealed record HackConfiguration
{
    public HackConfiguration(
        TimeSpan duration,
        double successChance,
        decimal rewardFraction,
        double securityIncrease)
    {
        if (duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(duration));
        if (!double.IsFinite(successChance) || successChance is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(successChance));
        if (rewardFraction is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(rewardFraction));
        if (!double.IsFinite(securityIncrease) || securityIncrease < 0)
            throw new ArgumentOutOfRangeException(nameof(securityIncrease));

        Duration = duration;
        SuccessChance = successChance;
        RewardFraction = rewardFraction;
        SecurityIncrease = securityIncrease;
    }

    public TimeSpan Duration { get; }

    public double SuccessChance { get; }

    public decimal RewardFraction { get; }

    public double SecurityIncrease { get; }

    public static HackConfiguration Default { get; } =
        new(TimeSpan.FromSeconds(5), 0.75, 0.10m, 0.10);
}
