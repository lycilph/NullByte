using System.Diagnostics;
using NullByte.Core.Content;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Persistence;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Activities;

[DebuggerDisplay("Active = {IsActive}, mode = {Mode}, target = {Target}, elapsed = {Elapsed}")]
internal sealed class ActivityState
{
    private readonly Dictionary<string, double> experienceGained = new(StringComparer.Ordinal);

    public bool IsActive => Target is not null;

    public ActivityTarget? Target { get; private set; }

    public ActivityMode Mode { get; private set; }

    public bool Repeat { get; private set; } = true;

    public int Attempts { get; private set; }

    public int Successes { get; private set; }

    public TimeSpan Elapsed { get; private set; }

    public decimal MoneySpent { get; private set; }

    public decimal MoneyEarned { get; private set; }

    public double FactionReputationGained { get; private set; }

    public double CompanyReputationGained { get; private set; }

    public ImmutableDictionary<string, double> ExperienceGained =>
        experienceGained.ToImmutableDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    public void Start(ActivityTarget target, ActivityMode mode, bool repeat = true)
    {
        ArgumentNullException.ThrowIfNull(target);
        ValidateTarget(target);
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (IsActive)
            throw new InvalidOperationException("An activity is already active.");

        Target = target;
        Mode = mode;
        Repeat = repeat;
        Attempts = 0;
        Successes = 0;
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

    public void RecordCrimeAttempt(bool succeeded)
    {
        EnsureActive();
        if (Target is not ActivityTarget.Crime)
            throw new InvalidOperationException("Only crime activities record attempts.");
        Attempts++;
        if (succeeded)
            Successes++;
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
        if (activity.Attempts < 0)
            throw new ArgumentException("Saved activity attempts cannot be negative.");
        if (activity.Successes < 0 || activity.Successes > activity.Attempts)
            throw new ArgumentException("Saved activity successes must be between zero and attempts.");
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
                    (!faction.WorkKinds.IsDefaultOrEmpty && !faction.WorkKinds.Contains(work.WorkKind)))
                {
                    throw new ArgumentException(
                        $"Saved activity work kind '{work.WorkKind}' is not offered by faction '{faction.Id}'.");
                }
                return;
            case ActivityTarget.CompanyWork work:
                if (string.IsNullOrWhiteSpace(work.CompanyId) ||
                    string.IsNullOrWhiteSpace(work.CareerId) ||
                    string.IsNullOrWhiteSpace(work.RankId))
                {
                    throw new ArgumentException("Saved company work requires company, career and rank IDs.");
                }
                var company = content.FindCompany(work.CompanyId);
                if (company is null)
                    throw new ArgumentException($"Saved activity references unknown company '{work.CompanyId}'.");
                var career = company.FindCareer(work.CareerId);
                if (career is null)
                {
                    throw new ArgumentException(
                        $"Saved activity references unknown career '{work.CareerId}' for company '{company.Id}'.");
                }
                if (career.FindRank(work.RankId) is null)
                {
                    throw new ArgumentException(
                        $"Saved activity references unknown rank '{work.RankId}' for career '{career.Id}' of company '{company.Id}'.");
                }
                return;
            case ActivityTarget.Crime work:
                if (string.IsNullOrWhiteSpace(work.CrimeId))
                    throw new ArgumentException("Saved crime activity requires a crime ID.");
                if (content.FindCrime(work.CrimeId) is null)
                    throw new ArgumentException($"Saved activity references unknown crime '{work.CrimeId}'.");
                return;
            case ActivityTarget.Study work:
                ValidateCourseTarget(work.CourseId, work.FacilityId, FacilityKind.University, content);
                return;
            case ActivityTarget.Training work:
                ValidateCourseTarget(work.CourseId, work.FacilityId, FacilityKind.Gym, content);
                return;
            default:
                throw new ArgumentException("Saved activity target is invalid.");
        }
    }

    private static void ValidateCourseTarget(
        string courseId,
        string facilityId,
        FacilityKind expectedKind,
        GameContent content)
    {
        if (string.IsNullOrWhiteSpace(courseId) || string.IsNullOrWhiteSpace(facilityId))
            throw new ArgumentException("Saved activity requires course and facility IDs.");
        var course = content.FindCourse(courseId);
        if (course is null)
            throw new ArgumentException($"Saved activity references unknown course '{courseId}'.");
        var facility = content.FindFacility(facilityId);
        if (facility is null)
            throw new ArgumentException($"Saved activity references unknown facility '{facilityId}'.");
        if (course.Kind != expectedKind || facility.Kind != expectedKind)
        {
            throw new ArgumentException(
                $"Saved activity course '{course.Id}' or facility '{facility.Id}' does not match the target kind '{expectedKind}'.");
        }
        if (!ActivityHandlers.IsFacilityAllowed(course, facility))
        {
            throw new ArgumentException(
                $"Saved activity facility '{facility.Id}' is not allowed for course '{course.Id}'.");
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
            ExperienceGained,
            Repeat,
            Attempts,
            Successes);

    public void Restore(SnapshotActivity? snapshot)
    {
        if (snapshot is null)
        {
            Target = null;
            Mode = default;
            Repeat = true;
            Attempts = 0;
            Successes = 0;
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
        Repeat = snapshot.Repeat;
        Attempts = snapshot.Attempts;
        Successes = snapshot.Successes;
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
            case ActivityTarget.Training training:
                ArgumentException.ThrowIfNullOrWhiteSpace(training.CourseId);
                ArgumentException.ThrowIfNullOrWhiteSpace(training.FacilityId);
                return;
            case ActivityTarget.FactionWork faction:
                ArgumentException.ThrowIfNullOrWhiteSpace(faction.FactionId);
                if (!Enum.IsDefined(faction.WorkKind))
                    throw new ArgumentOutOfRangeException(nameof(target));
                return;
            case ActivityTarget.CompanyWork company:
                ArgumentException.ThrowIfNullOrWhiteSpace(company.CompanyId);
                ArgumentException.ThrowIfNullOrWhiteSpace(company.CareerId);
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
