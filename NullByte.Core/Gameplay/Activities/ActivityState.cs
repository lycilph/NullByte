using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

internal sealed class ActivityState
{
    private readonly Dictionary<string, double> experienceGained = new(StringComparer.Ordinal);

    public bool IsActive => Target is not null;

    public ActivityTarget? Target { get; private set; }

    public ActivityMode Mode { get; private set; }

    public TimeSpan Elapsed { get; private set; }

    public decimal MoneySpent { get; private set; }

    public decimal MoneyEarned { get; private set; }

    public double FactionReputationGained { get; private set; }

    public double CompanyReputationGained { get; private set; }

    public ImmutableDictionary<string, double> ExperienceGained =>
        experienceGained.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    public void Start(ActivityTarget target, ActivityMode mode)
    {
        ArgumentNullException.ThrowIfNull(target);
        ValidateTarget(target);
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (IsActive)
            throw new InvalidOperationException("An activity is already active.");

        Target = target;
        Mode = mode;
        Elapsed = TimeSpan.Zero;
        MoneySpent = 0m;
        MoneyEarned = 0m;
        FactionReputationGained = 0d;
        CompanyReputationGained = 0d;
        experienceGained.Clear();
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
        if (Target is not ActivityTarget.CompanyWork company)
            throw new InvalidOperationException("Only company work has a rank.");
        Target = company with { RankId = rankId };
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

    public void Stop() => Target = null;

    internal static void ValidateSnapshot(SnapshotActivity? activity, SnapshotValidationContext context)
    {
        if (activity is null)
            return;
        if (activity.Target is null)
            throw new ArgumentException("Saved activity target is missing.");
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
        switch (activity.Target)
        {
            case ActivityTarget.FactionWork work:
                if (string.IsNullOrWhiteSpace(work.FactionId))
                    throw new ArgumentException("Saved faction work requires a faction ID.");
                var faction = content.FindFaction(work.FactionId);
                if (faction is null)
                    throw new ArgumentException($"Saved activity references unknown faction '{work.FactionId}'.");
                if (!Enum.IsDefined(work.WorkKind) ||
                    (faction.WorkKinds.IsDefaultOrEmpty is false && !faction.WorkKinds.Contains(work.WorkKind)))
                {
                    throw new ArgumentException(
                        $"Saved activity work kind '{work.WorkKind}' is not offered by faction '{faction.Id}'.");
                }
                return;
            case ActivityTarget.CompanyWork work:
                if (string.IsNullOrWhiteSpace(work.CompanyId) || string.IsNullOrWhiteSpace(work.RankId))
                    throw new ArgumentException("Saved company work requires company and rank IDs.");
                var company = content.FindCompany(work.CompanyId);
                if (company is null)
                    throw new ArgumentException($"Saved activity references unknown company '{work.CompanyId}'.");
                if (company.FindRank(work.RankId) is null)
                {
                    throw new ArgumentException(
                        $"Saved activity references unknown rank '{work.RankId}' for company '{company.Id}'.");
                }
                return;
            case ActivityTarget.Crime work:
                if (string.IsNullOrWhiteSpace(work.CrimeId))
                    throw new ArgumentException("Saved crime activity requires a crime ID.");
                if (content.FindCrime(work.CrimeId) is null)
                    throw new ArgumentException($"Saved activity references unknown crime '{work.CrimeId}'.");
                return;
            case ActivityTarget.Study work:
                if (string.IsNullOrWhiteSpace(work.CourseId) || string.IsNullOrWhiteSpace(work.FacilityId))
                    throw new ArgumentException("Saved activity requires course and facility IDs.");
                var course = content.FindCourse(work.CourseId);
                if (course is null)
                    throw new ArgumentException($"Saved activity references unknown course '{work.CourseId}'.");
                var facility = content.FindFacility(work.FacilityId);
                if (facility is null)
                    throw new ArgumentException($"Saved activity references unknown facility '{work.FacilityId}'.");
                if (!course.AllowedFacilityIds.IsDefaultOrEmpty &&
                    !course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase))
                {
                    throw new ArgumentException(
                        $"Saved activity facility '{facility.Id}' is not allowed for course '{course.Id}'.");
                }
                return;
            default:
                throw new ArgumentException("Saved activity target is invalid.");
        }
    }

    public SnapshotActivity? Capture() => Target is null
        ? null
        : new SnapshotActivity(
            Target,
            Mode,
            Elapsed,
            MoneySpent,
            MoneyEarned,
            FactionReputationGained,
            CompanyReputationGained,
            ExperienceGained);

    public void Restore(SnapshotActivity? snapshot)
    {
        if (snapshot is null)
        {
            Target = null;
            Mode = default;
            Elapsed = TimeSpan.Zero;
            MoneySpent = 0m;
            MoneyEarned = 0m;
            FactionReputationGained = 0d;
            CompanyReputationGained = 0d;
            experienceGained.Clear();
            return;
        }

        if (snapshot.Target is null)
            throw new ArgumentException("Saved activity target is missing.");
        Target = snapshot.Target;
        Mode = snapshot.Mode;
        Elapsed = snapshot.Elapsed;
        MoneySpent = snapshot.MoneySpent;
        MoneyEarned = snapshot.MoneyEarned;
        FactionReputationGained = snapshot.FactionReputationGained;
        CompanyReputationGained = snapshot.CompanyReputationGained;
        experienceGained.Clear();
        if (snapshot.ExperienceGained is not null)
        {
            foreach (var (skillId, amount) in snapshot.ExperienceGained)
                experienceGained[skillId] = amount;
        }
    }

    private static void ValidateTarget(ActivityTarget target)
    {
        switch (target)
        {
            case ActivityTarget.Study study:
                ArgumentException.ThrowIfNullOrWhiteSpace(study.CourseId);
                ArgumentException.ThrowIfNullOrWhiteSpace(study.FacilityId);
                return;
            case ActivityTarget.FactionWork faction:
                ArgumentException.ThrowIfNullOrWhiteSpace(faction.FactionId);
                if (!Enum.IsDefined(faction.WorkKind))
                    throw new ArgumentOutOfRangeException(nameof(target));
                return;
            case ActivityTarget.CompanyWork company:
                ArgumentException.ThrowIfNullOrWhiteSpace(company.CompanyId);
                ArgumentException.ThrowIfNullOrWhiteSpace(company.RankId);
                return;
            case ActivityTarget.Crime crime:
                ArgumentException.ThrowIfNullOrWhiteSpace(crime.CrimeId);
                return;
            default:
                throw new ArgumentException("Unknown activity target.", nameof(target));
        }
    }

    private void EnsureActive()
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
    }
}
