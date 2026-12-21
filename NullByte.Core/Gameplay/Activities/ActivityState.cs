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
