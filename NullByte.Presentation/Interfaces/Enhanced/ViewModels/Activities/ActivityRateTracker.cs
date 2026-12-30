using NullByte.Core.Gameplay.Activities;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

/// <summary>
/// Derives the effective XP/s of a running course from consecutive view
/// snapshots, so mode and multiplier changes are reflected without Core
/// formula duplication.
/// </summary>
public sealed class ActivityRateTracker
{
    private ActivityTarget? target;
    private string? skillId;
    private TimeSpan previousElapsed;
    private double previousExperience;
    private bool hasSample;

    public double? Rate { get; private set; }

    public void Reset()
    {
        target = null;
        skillId = null;
        previousElapsed = TimeSpan.Zero;
        previousExperience = 0d;
        hasSample = false;
        Rate = null;
    }

    public void Observe(
        ActivityTarget? currentTarget,
        string currentSkillId,
        TimeSpan elapsed,
        double experience)
    {
        if (currentTarget is null || !Equals(currentTarget, target) || !string.Equals(currentSkillId, skillId, StringComparison.Ordinal))
        {
            target = currentTarget;
            skillId = currentSkillId;
            previousElapsed = elapsed;
            previousExperience = experience;
            hasSample = currentTarget is not null;
            Rate = null;
            return;
        }

        if (!hasSample)
        {
            previousElapsed = elapsed;
            previousExperience = experience;
            hasSample = true;
            return;
        }

        if (elapsed > previousElapsed)
        {
            var deltaSeconds = (elapsed - previousElapsed).TotalSeconds;
            var deltaExperience = experience - previousExperience;
            Rate = deltaSeconds > 0d ? Math.Max(0d, deltaExperience / deltaSeconds) : Rate;
        }

        previousElapsed = elapsed;
        previousExperience = experience;
    }
}
