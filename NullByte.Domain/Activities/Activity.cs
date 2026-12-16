namespace NullByte.Domain.Activities;

public sealed class Activity
{
    public Activity(
        ActivityKind kind,
        string definitionId,
        ActivityMode mode,
        double durationSeconds = 0,
        bool repeat = true,
        string? facilityId = null,
        string? companyId = null,
        string? careerId = null,
        int rankIndex = 0,
        NullByte.Domain.Progression.FactionWorkKind? factionWorkKind = null,
        double factionFavorAtStart = 0)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionId);
        if (!double.IsFinite(durationSeconds) || durationSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        ArgumentOutOfRangeException.ThrowIfNegative(rankIndex);
        if (factionWorkKind is not null && !Enum.IsDefined(factionWorkKind.Value)) throw new ArgumentOutOfRangeException(nameof(factionWorkKind));
        if (!double.IsFinite(factionFavorAtStart) || factionFavorAtStart < 0) throw new ArgumentOutOfRangeException(nameof(factionFavorAtStart));
        if (kind == ActivityKind.FactionWork && factionWorkKind is null) throw new ArgumentException("Faction work requires a work kind.", nameof(factionWorkKind));

        Kind = kind;
        DefinitionId = definitionId;
        Mode = mode;
        DurationSeconds = durationSeconds;
        Repeat = repeat;
        FacilityId = facilityId;
        CompanyId = companyId;
        CareerId = careerId;
        RankIndex = rankIndex;
        FactionWorkKind = factionWorkKind;
        FactionFavorAtStart = factionFavorAtStart;
    }

    public ActivityKind Kind { get; }
    public ActivityLifecycle Lifecycle { get; private set; } = ActivityLifecycle.Active;
    public string DefinitionId { get; }
    public ActivityMode Mode { get; private set; }
    public double DurationSeconds { get; }
    public bool Repeat { get; }
    public string? FacilityId { get; }
    public string? CompanyId { get; }
    public string? CareerId { get; }
    public int RankIndex { get; private set; }
    public NullByte.Domain.Progression.FactionWorkKind? FactionWorkKind { get; }
    public double FactionFavorAtStart { get; }
    public TimeSpan Elapsed { get; private set; }
    public double CycleSeconds { get; private set; }
    public double MoneyEarned { get; private set; }
    public double ExperienceEarned { get; private set; }
    public int Attempts { get; private set; }
    public int Successes { get; private set; }

    public void Advance(TimeSpan elapsed, double cycleSeconds = 0, double money = 0, double xp = 0, int attempts = 0, int successes = 0)
    {
        if (elapsed < TimeSpan.Zero || !double.IsFinite(cycleSeconds) || cycleSeconds < 0 || !double.IsFinite(money) || !double.IsFinite(xp) || xp < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (attempts < 0 || successes < 0 || successes > attempts)
            throw new ArgumentOutOfRangeException(nameof(attempts));

        Elapsed += elapsed;
        CycleSeconds = cycleSeconds;
        MoneyEarned += money;
        ExperienceEarned += xp;
        Attempts += attempts;
        Successes += successes;
    }

    public void Promote(int ranks)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(ranks);
        RankIndex = checked(RankIndex + ranks);
    }

    internal void SetMode(ActivityMode mode) => Mode = mode;
    internal void SetLifecycle(ActivityLifecycle lifecycle) => Lifecycle = lifecycle;

    public void Restore(TimeSpan elapsed, double cycleSeconds, double money, double xp, int attempts, int successes)
    {
        if (elapsed < TimeSpan.Zero || !double.IsFinite(cycleSeconds) || cycleSeconds < 0 ||
            !double.IsFinite(money) || !double.IsFinite(xp) || xp < 0 ||
            attempts < 0 || successes < 0 || successes > attempts)
        {
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        }

        Elapsed = elapsed;
        CycleSeconds = cycleSeconds;
        MoneyEarned = money;
        ExperienceEarned = xp;
        Attempts = attempts;
        Successes = successes;
    }
}
