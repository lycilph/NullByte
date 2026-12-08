namespace NullByte.Domain.Gameplay;

public sealed record ServerHackOutcome(bool Succeeded, decimal MoneyStolen, double ExperienceGained, double SecurityIncrease);
public sealed record GrowOutcome(decimal MoneyGrown, double ExperienceGained, double SecurityIncrease);
public sealed record WeakenOutcome(double SecurityReduced, double ExperienceGained);
public sealed record BackdoorOutcome();
