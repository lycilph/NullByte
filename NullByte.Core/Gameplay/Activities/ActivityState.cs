using NullByte.Core.Persistence;

namespace NullByte.Core.Gameplay.Activities;

internal sealed class ActivityState
{
    public bool IsActive { get; private set; }

    public ActivityKind Kind { get; private set; }

    public string CourseId { get; private set; } = string.Empty;

    public string FacilityId { get; private set; } = string.Empty;

    public ActivityMode Mode { get; private set; }

    public TimeSpan Elapsed { get; private set; }

    public decimal MoneySpent { get; private set; }

    public double HackingExperienceGained { get; private set; }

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
        Mode = mode;
        Elapsed = TimeSpan.Zero;
        MoneySpent = 0m;
        HackingExperienceGained = 0d;
    }

    public void SetMode(ActivityMode mode)
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        Mode = mode;
    }

    public void Advance(TimeSpan elapsed, decimal moneySpent, double hackingExperienceGained)
    {
        if (!IsActive)
            throw new InvalidOperationException("No activity is active.");
        if (elapsed < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        if (moneySpent < 0m)
            throw new ArgumentOutOfRangeException(nameof(moneySpent));
        if (!double.IsFinite(hackingExperienceGained) || hackingExperienceGained < 0d)
            throw new ArgumentOutOfRangeException(nameof(hackingExperienceGained));

        Elapsed += elapsed;
        MoneySpent += moneySpent;
        HackingExperienceGained += hackingExperienceGained;
    }

    public void Stop() => IsActive = false;

    public SnapshotActivity? Capture() => IsActive
        ? new SnapshotActivity(Kind, CourseId, FacilityId, Mode, Elapsed, MoneySpent, HackingExperienceGained)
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
        Mode = snapshot.Mode;
        Elapsed = snapshot.Elapsed;
        MoneySpent = snapshot.MoneySpent;
        HackingExperienceGained = snapshot.HackingExperienceGained;
    }
}
