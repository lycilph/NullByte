using System.Collections.Immutable;
using NullByte.Domain.Players;

namespace NullByte.Domain.Activities;

public enum ActivityKind
{
    Study,
    Training,
    Work,
    Crime
}

public enum ActivityMode
{
    Focused,
    Background
}

public enum ActivityLifecycle
{
    Active,
    Stopped,
    Completed
}

public sealed record CourseDefinition(
    string Id,
    ActivityKind Kind,
    decimal CostPerSecond,
    ImmutableDictionary<SkillKind, double> ExperiencePerSecond,
    ImmutableArray<string> AllowedFacilityIds = default);

public sealed record FacilityDefinition(
    string Id,
    ActivityKind Kind,
    double ExperienceMultiplier,
    decimal CostMultiplier);

public sealed record JobRankDefinition(
    string Title,
    double SalaryPerSecond,
    double ReputationPerSecond,
    double RequiredReputation,
    ImmutableDictionary<SkillKind, int> RequiredLevels,
    ImmutableDictionary<SkillKind, double> ExperiencePerSecond,
    ImmutableDictionary<SkillKind, double> ReputationWeights)
{
    public double ReputationSkillFloor { get; init; }
}

public sealed record CareerDefinition(string Id, ImmutableArray<JobRankDefinition> Ranks);

public sealed record CompanyDefinition(string Id, ImmutableArray<CareerDefinition> Careers);

public sealed record CrimeDefinition(
    string Id,
    double DurationSeconds,
    decimal Reward,
    double Difficulty,
    ImmutableDictionary<SkillKind, double> Experience,
    ImmutableDictionary<SkillKind, double> SuccessWeights);

/// <summary>Static activity definitions, separate from player-specific activity state.</summary>
public sealed class ActivityCatalog
{
    public ActivityCatalog(
        ImmutableArray<CourseDefinition> courses,
        ImmutableArray<FacilityDefinition> facilities,
        ImmutableArray<CompanyDefinition> companies,
        ImmutableArray<CrimeDefinition> crimes)
    {
        if (courses.IsDefault || facilities.IsDefault || companies.IsDefault || crimes.IsDefault)
        {
            throw new ArgumentException("Activity catalogue collections must be initialized.");
        }

        Courses = courses;
        Facilities = facilities;
        Companies = companies;
        Crimes = crimes;
    }

    public ImmutableArray<CourseDefinition> Courses { get; }
    public ImmutableArray<FacilityDefinition> Facilities { get; }
    public ImmutableArray<CompanyDefinition> Companies { get; }
    public ImmutableArray<CrimeDefinition> Crimes { get; }

    /// <summary>A small fallback catalogue for direct Core runtime construction without a content provider.</summary>
    public static ActivityCatalog Default { get; } = CreateDefault();

    private static ActivityCatalog CreateDefault()
    {
        static ImmutableDictionary<SkillKind, double> Xp(SkillKind skill, double value) =>
            ImmutableDictionary<SkillKind, double>.Empty.Add(skill, value);

        static ImmutableDictionary<SkillKind, int> Requirement(SkillKind skill, int value) =>
            ImmutableDictionary<SkillKind, int>.Empty.Add(skill, value);

        static ImmutableDictionary<SkillKind, double> Weight(SkillKind skill) => Xp(skill, 1);

        var emptyLevels = ImmutableDictionary<SkillKind, int>.Empty;
        var careers = ImmutableArray.Create(
            new CareerDefinition("software", [
                new JobRankDefinition("Junior Developer", 1, .1, 0, emptyLevels, Xp(SkillKind.Hacking, .1), Weight(SkillKind.Hacking)),
                new JobRankDefinition("Senior Developer", 4, .5, 100, Requirement(SkillKind.Hacking, 5), Xp(SkillKind.Hacking, .3), Weight(SkillKind.Hacking))]),
            new CareerDefinition("security", [
                new JobRankDefinition("Security Guard", 1.5, .15, 0, emptyLevels, Xp(SkillKind.Defense, .1), Weight(SkillKind.Defense)),
                new JobRankDefinition("Security Officer", 5, .6, 100, Requirement(SkillKind.Defense, 5), Xp(SkillKind.Defense, .3), Weight(SkillKind.Defense))]));

        return new ActivityCatalog(
            [
                new("computer-science", ActivityKind.Study, 0, Xp(SkillKind.Hacking, .5)),
                new("algorithms", ActivityKind.Study, 40, Xp(SkillKind.Hacking, 2)),
                new("management", ActivityKind.Study, 40, Xp(SkillKind.Charisma, 1)),
                new("leadership", ActivityKind.Study, 80, Xp(SkillKind.Charisma, 2)),
                new("strength", ActivityKind.Training, 30, Xp(SkillKind.Strength, 1)),
                new("defense", ActivityKind.Training, 30, Xp(SkillKind.Defense, 1)),
                new("dexterity", ActivityKind.Training, 30, Xp(SkillKind.Dexterity, 1)),
                new("agility", ActivityKind.Training, 30, Xp(SkillKind.Agility, 1))
            ],
            [
                new("rothman-university", ActivityKind.Study, 1, 1),
                new("summit-university", ActivityKind.Study, 2, 3),
                new("iron-gym", ActivityKind.Training, 1, 1),
                new("powerhouse-gym", ActivityKind.Training, 2, 4)
            ],
            [new("pixelworks", careers)],
            [
                new("shoplift", 2, 300, .05, Xp(SkillKind.Dexterity, 2).Add(SkillKind.Agility, 2),
                    Weight(SkillKind.Dexterity).SetItem(SkillKind.Agility, 1)),
                new("mug", 4, 720, .2, Xp(SkillKind.Strength, 3).Add(SkillKind.Defense, 3).Add(SkillKind.Dexterity, 3).Add(SkillKind.Agility, 3),
                    Xp(SkillKind.Strength, 1.5).Add(SkillKind.Defense, .5).Add(SkillKind.Dexterity, 1.5).Add(SkillKind.Agility, .5)),
                new("rob-store", 60, 8000, .2, Xp(SkillKind.Hacking, 30).Add(SkillKind.Dexterity, 45).Add(SkillKind.Agility, 45),
                    Xp(SkillKind.Hacking, .5).Add(SkillKind.Dexterity, 2).Add(SkillKind.Agility, 1))
            ]);
    }
}

public sealed class ActivityState
{
    public Activity? Current { get; private set; }
    public Activity? LastActivity { get; private set; }

    public bool TryStart(Activity activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (Current is not null) return false;

        activity.SetLifecycle(ActivityLifecycle.Active);
        Current = activity;
        LastActivity = null;
        return true;
    }

    public Activity? Stop() => End(ActivityLifecycle.Stopped);

    public Activity? Complete() => End(ActivityLifecycle.Completed);

    public bool SetMode(ActivityMode mode)
    {
        if (!Enum.IsDefined(mode) || Current is null) return false;
        Current.SetMode(mode);
        return true;
    }

    public void Restore(Activity? activity)
    {
        Current = activity;
        if (activity is not null) activity.SetLifecycle(ActivityLifecycle.Active);
        LastActivity = null;
    }

    private Activity? End(ActivityLifecycle lifecycle)
    {
        var previous = Current;
        if (previous is null) return null;

        previous.SetLifecycle(lifecycle);
        LastActivity = previous;
        Current = null;
        return previous;
    }
}

public sealed class Employment
{
    private readonly Dictionary<string, double> reputation = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (string Career, int Rank)> jobs = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, double> Reputation => reputation;
    public IReadOnlyDictionary<string, (string Career, int Rank)> Jobs => jobs;

    public double GetReputation(string company) => reputation.GetValueOrDefault(company);

    public void AddReputation(string company, double amount)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(company);
        if (!double.IsFinite(amount) || amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        reputation[company] = GetReputation(company) + amount;
    }

    public (string Career, int Rank)? GetJob(string company) =>
        jobs.TryGetValue(company, out var value) ? value : null;

    public void SetJob(string company, string career, int rank)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(company);
        ArgumentException.ThrowIfNullOrWhiteSpace(career);
        ArgumentOutOfRangeException.ThrowIfNegative(rank);
        jobs[company] = (career, rank);
    }

    public void Restore(
        IEnumerable<KeyValuePair<string, double>> savedReputation,
        IEnumerable<KeyValuePair<string, (string Career, int Rank)>> savedJobs)
    {
        ArgumentNullException.ThrowIfNull(savedReputation);
        ArgumentNullException.ThrowIfNull(savedJobs);
        foreach (var item in savedReputation)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || !double.IsFinite(item.Value) || item.Value < 0)
                throw new ArgumentException("Saved company reputation is invalid.", nameof(savedReputation));
            reputation.Add(item.Key, item.Value);
        }

        foreach (var item in savedJobs)
        {
            if (string.IsNullOrWhiteSpace(item.Key) || string.IsNullOrWhiteSpace(item.Value.Career) || item.Value.Rank < 0)
                throw new ArgumentException("Saved company employment is invalid.", nameof(savedJobs));
            jobs.Add(item.Key, item.Value);
        }
    }
}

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
        int rankIndex = 0)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        ArgumentException.ThrowIfNullOrWhiteSpace(definitionId);
        if (!double.IsFinite(durationSeconds) || durationSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(durationSeconds));
        ArgumentOutOfRangeException.ThrowIfNegative(rankIndex);

        Kind = kind;
        DefinitionId = definitionId;
        Mode = mode;
        DurationSeconds = durationSeconds;
        Repeat = repeat;
        FacilityId = facilityId;
        CompanyId = companyId;
        CareerId = careerId;
        RankIndex = rankIndex;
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
