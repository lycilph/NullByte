using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Persistence;

namespace NullByte.Core.Gameplay.Activities;

internal sealed class ActivityState
{
    public bool IsActive { get; private set; }

    public ActivityKind Kind { get; private set; }

    public string CourseId { get; private set; } = string.Empty;

    public string FacilityId { get; private set; } = string.Empty;

    public string FactionId { get; private set; } = string.Empty;

    public FactionWorkKind WorkKind { get; private set; }

    public ActivityMode Mode { get; private set; }

    public TimeSpan Elapsed { get; private set; }

    public decimal MoneySpent { get; private set; }

    public double HackingExperienceGained { get; private set; }

    public double FactionReputationGained { get; private set; }

    public void Start(ActivityKind kind, string courseId, string facilityId, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(courseId);
        ArgumentException.ThrowIfNullOrWhiteSpace(facilityId);
        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (IsActive)
            throw new InvalidOperationException("An activity is already active.");

        IsActive = true;
        Kind = kind;
        CourseId = courseId;
        FacilityId = facilityId;
        FactionId = string.Empty;
        WorkKind = default;
        Mode = mode;
        Elapsed = TimeSpan.Zero;
        MoneySpent = 0m;
        HackingExperienceGained = 0d;
        FactionReputationGained = 0d;
    }

    public void StartFactionWork(string factionId, FactionWorkKind workKind, ActivityMode mode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(factionId);
        if (!Enum.IsDefined(workKind))
            throw new ArgumentOutOfRangeException(nameof(workKind));
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        if (IsActive)
            throw new InvalidOperationException("An activity is already active.");

        IsActive = true;
        Kind = ActivityKind.FactionWork;
        CourseId = string.Empty;
        FacilityId = string.Empty;
        FactionId = factionId;
        WorkKind = workKind;
        Mode = mode;
        Elapsed = TimeSpan.Zero;
        MoneySpent = 0m;
        HackingExperienceGained = 0d;
        FactionReputationGained = 0d;
    }

    public void SetMode(ActivityMode mode)
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        Mode = mode;
    }

    public void Advance(
        TimeSpan elapsed,
        decimal moneySpent,
        double hackingExperienceGained,
        double factionReputationGained = 0d)
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (moneySpent < 0m)
            throw new ArgumentOutOfRangeException(nameof(moneySpent));
        if (!double.IsFinite(hackingExperienceGained) || hackingExperienceGained < 0d)
            throw new ArgumentOutOfRangeException(nameof(hackingExperienceGained));
        if (!double.IsFinite(factionReputationGained) || factionReputationGained < 0d)
            throw new ArgumentOutOfRangeException(nameof(factionReputationGained));

        Elapsed += elapsed;
        MoneySpent += moneySpent;
        HackingExperienceGained += hackingExperienceGained;
        FactionReputationGained += factionReputationGained;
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
        if (!double.IsFinite(activity.HackingExperienceGained) || activity.HackingExperienceGained < 0d)
            throw new ArgumentException("Saved activity experience gained must be finite and non-negative.");
        if (!double.IsFinite(activity.FactionReputationGained) || activity.FactionReputationGained < 0d)
            throw new ArgumentException("Saved activity faction reputation gained must be finite and non-negative.");

        var content = context.Content;
        if (activity.Kind == ActivityKind.FactionWork)
        {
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
        }

        if (string.IsNullOrWhiteSpace(activity.CourseId) || string.IsNullOrWhiteSpace(activity.FacilityId))
            throw new ArgumentException("Saved activity requires course and facility IDs.");
        var course = content.FindStudyCourse(activity.CourseId);
        if (course is null)
            throw new ArgumentException($"Saved activity references unknown course '{activity.CourseId}'.");
        var facility = content.FindStudyFacility(activity.FacilityId);
        if (facility is null)
            throw new ArgumentException($"Saved activity references unknown facility '{activity.FacilityId}'.");
        if (!course.AllowedFacilityIds.IsDefaultOrEmpty &&
            !course.AllowedFacilityIds.Contains(facility.Id, StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException(
                $"Saved activity facility '{facility.Id}' is not allowed for course '{course.Id}'.");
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
            HackingExperienceGained,
            FactionId,
            WorkKind,
            FactionReputationGained)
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
        HackingExperienceGained = snapshot.HackingExperienceGained;
        FactionReputationGained = snapshot.FactionReputationGained;
    }
}
