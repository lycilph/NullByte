using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

internal sealed class ActivityState
{
    private readonly Dictionary<string, double> experienceGained = new(StringComparer.Ordinal);

    public bool IsActive { get; private set; }

    public ActivityKind Kind { get; private set; }

    public string CourseId { get; private set; } = string.Empty;

    public string FacilityId { get; private set; } = string.Empty;

    public string FactionId { get; private set; } = string.Empty;

    public FactionWorkKind WorkKind { get; private set; }

    public string CompanyId { get; private set; } = string.Empty;

    public string RankId { get; private set; } = string.Empty;

    public string CrimeId { get; private set; } = string.Empty;

    public ActivityMode Mode { get; private set; }

    public TimeSpan Elapsed { get; private set; }

    public decimal MoneySpent { get; private set; }

    public decimal MoneyEarned { get; private set; }

    public double FactionReputationGained { get; private set; }

    public double CompanyReputationGained { get; private set; }

    public ImmutableDictionary<string, double> ExperienceGained =>
        experienceGained.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    public void StartCourse(string courseId, string facilityId, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(facilityId);
        Start(ActivityKind.Study, mode);
        CourseId = courseId;
        FacilityId = facilityId;
    }

    public void StartFactionWork(string factionId, FactionWorkKind workKind, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!Enum.IsDefined(workKind))
            throw new ArgumentOutOfRangeException(nameof(workKind));
        Start(ActivityKind.FactionWork, mode);
        FactionId = factionId;
        WorkKind = workKind;
    }

    public void StartCompanyWork(string companyId, string rankId, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(companyId);
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        Start(ActivityKind.CompanyWork, mode);
        CompanyId = companyId;
        RankId = rankId;
    }

    public void StartCrime(string crimeId, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(crimeId);
        Start(ActivityKind.Crime, mode);
        CrimeId = crimeId;
    }

    public void SetMode(ActivityMode mode)
    {
        EnsureActive();
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        Mode = mode;
    }

    public void SetRank(string rankId)
    {
        EnsureActive();
        ArgumentException.ThrowIfNullOrWhiteSpace(rankId);
        if (Kind != ActivityKind.CompanyWork)
            throw new InvalidOperationException("Only company work has a rank.");
        RankId = rankId;
    }

    public void AdvanceElapsed(TimeSpan elapsed)
    {
        EnsureActive();
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        Elapsed += elapsed;
    }

    public void AddMoneySpent(decimal amount)
    {
        EnsureActive();
        if (amount < 0m)
            throw new ArgumentOutOfRangeException(nameof(amount));
        MoneySpent += amount;
    }

    public void AddMoneyEarned(decimal amount)
    {
        EnsureActive();
        if (amount < 0m)
            throw new ArgumentOutOfRangeException(nameof(amount));
        MoneyEarned += amount;
    }

    public void AddExperience(string skillId, double amount)
    {
        EnsureActive();
        if (!SkillIds.IsKnown(skillId))
            throw new ArgumentOutOfRangeException(nameof(skillId));
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount));
        experienceGained[skillId] = experienceGained.GetValueOrDefault(skillId) + amount;
    }

    public void AddFactionReputation(double amount)
    {
        EnsureActive();
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount));
        FactionReputationGained += amount;
    }

    public void AddCompanyReputation(double amount)
    {
        EnsureActive();
        if (!double.IsFinite(amount) || amount < 0d)
            throw new ArgumentOutOfRangeException(nameof(amount));
        CompanyReputationGained += amount;
    }

    public void Stop() => IsActive = false;

    internal static void ValidateSnapshot(SnapshotActivity? activity, SnapshotValidationContext context)
    {
        if (activity is null)
            return;
        if (!Enum.IsDefined(activity.Kind))
            throw new ArgumentException("Saved activity kind is invalid.");
        if (!Enum.IsDefined(activity.Mode))
            throw new ArgumentException("Saved activity mode is invalid.");
        if (activity.Elapsed < TimeSpan.Zero)
            throw new ArgumentException("Saved activity elapsed time cannot be negative.");
        if (activity.MoneySpent < 0m)
            throw new ArgumentException("Saved activity money spent cannot be negative.");
        if (activity.MoneyEarned < 0m)
            throw new ArgumentException("Saved activity money earned cannot be negative.");
        if (!double.IsFinite(activity.FactionReputationGained) || activity.FactionReputationGained < 0d)
            throw new ArgumentException("Saved activity faction reputation gained must be finite and non-negative.");
        if (!double.IsFinite(activity.CompanyReputationGained) || activity.CompanyReputationGained < 0d)
            throw new ArgumentException("Saved activity company reputation gained must be finite and non-negative.");
        if (activity.ExperienceGained is null)
            throw new ArgumentException("Saved activity experience state is missing.");
        foreach (var (skillId, amount) in activity.ExperienceGained)
        {
            if (!SkillIds.IsKnown(skillId))
                throw new ArgumentException($"Saved activity references unknown skill '{skillId}'.");
            if (!double.IsFinite(amount) || amount < 0d)
                throw new ArgumentException("Saved activity experience gained must be finite and non-negative.");
        }

        var content = context.Content;
        switch (activity.Kind)
        {
            case ActivityKind.FactionWork:
                if (string.IsNullOrWhiteSpace(activity.FactionId))
                    throw new ArgumentException("Saved faction work requires a faction ID.");
                var faction = content.FindFaction(activity.FactionId);
                if (faction is null)
                    throw new ArgumentException($"Saved activity references unknown faction '{activity.FactionId}'.");
                if (!Enum.IsDefined(activity.WorkKind) ||
                    (faction.WorkKinds.IsDefaultOrEmpty is false && !faction.WorkKinds.Contains(activity.WorkKind)))
                {
                    throw new ArgumentException(
                        $"Saved activity work kind '{activity.WorkKind}' is not offered by faction '{faction.Id}'.");
                }
                return;
            case ActivityKind.CompanyWork:
                if (string.IsNullOrWhiteSpace(activity.CompanyId) || string.IsNullOrWhiteSpace(activity.RankId))
                    throw new ArgumentException("Saved company work requires company and rank IDs.");
                var company = content.FindCompany(activity.CompanyId);
                if (company is null)
                    throw new ArgumentException($"Saved activity references unknown company '{activity.CompanyId}'.");
                if (CompanyRules.FindRank(company, activity.RankId) is null)
                {
                    throw new ArgumentException(
                        $"Saved activity references unknown rank '{activity.RankId}' for company '{company.Id}'.");
                }
                return;
            case ActivityKind.Crime:
                if (string.IsNullOrWhiteSpace(activity.CrimeId))
                    throw new ArgumentException("Saved crime activity requires a crime ID.");
                if (content.FindCrime(activity.CrimeId) is null)
                    throw new ArgumentException($"Saved activity references unknown crime '{activity.CrimeId}'.");
                return;
            case ActivityKind.Study:
                if (string.IsNullOrWhiteSpace(activity.CourseId) || string.IsNullOrWhiteSpace(activity.FacilityId))
                    throw new ArgumentException("Saved activity requires course and facility IDs.");
                var course = content.FindCourse(activity.CourseId);
                if (course is null)
                    throw new ArgumentException($"Saved activity references unknown course '{activity.CourseId}'.");
                var facility = content.FindFacility(activity.FacilityId);
                if (facility is null)
                    throw new ArgumentException($"Saved activity references unknown facility '{activity.FacilityId}'.");
                if (!course.AllowedFacilityIds.IsDefaultOrEmpty &&
                    !course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        $"Saved activity facility '{facility.Id}' is not allowed for course '{course.Id}'.");
                }
                return;
            default:
                throw new ArgumentException("Saved activity kind is invalid.");
        }
    }

    public SnapshotActivity? Capture() => IsActive
        ? new SnapshotActivity(
            Kind,
            CourseId,
            FacilityId,
            Mode,
            Elapsed,
            MoneySpent,
            ExperienceGained,
            FactionId,
            WorkKind,
            FactionReputationGained,
            CompanyId,
            RankId,
            CrimeId,
            MoneyEarned,
            CompanyReputationGained)
        : null;

    public void Restore(SnapshotActivity? snapshot)
    {
        if (snapshot is null)
        {
            IsActive = false;
            return;
        }

        IsActive = true;
        Kind = snapshot.Kind;
        CourseId = snapshot.CourseId;
        FacilityId = snapshot.FacilityId;
        FactionId = snapshot.FactionId;
        WorkKind = snapshot.WorkKind;
        Mode = snapshot.Mode;
        Elapsed = snapshot.Elapsed;
        MoneySpent = snapshot.MoneySpent;
        MoneyEarned = snapshot.MoneyEarned;
        FactionReputationGained = snapshot.FactionReputationGained;
        CompanyReputationGained = snapshot.CompanyReputationGained;
        CompanyId = snapshot.CompanyId;
        RankId = snapshot.RankId;
        CrimeId = snapshot.CrimeId;
        experienceGained.Clear();
        if (snapshot.ExperienceGained is not null)
        {
            foreach (var (skillId, amount) in snapshot.ExperienceGained)
                experienceGained[skillId] = amount;
        }
    }

    private void Start(ActivityKind kind, ActivityMode mode)
    {
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (IsActive)
            throw new InvalidOperationException("An activity is already active.");

        IsActive = true;
        Kind = kind;
        CourseId = string.Empty;
        FacilityId = string.Empty;
        FactionId = string.Empty;
        WorkKind = default;
        CompanyId = string.Empty;
        RankId = string.Empty;
        CrimeId = string.Empty;
        Mode = mode;
        Elapsed = TimeSpan.Zero;
        MoneySpent = 0m;
        MoneyEarned = 0m;
        FactionReputationGained = 0d;
        CompanyReputationGained = 0d;
        experienceGained.Clear();
    }

    private void EnsureActive()
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
    }
}
