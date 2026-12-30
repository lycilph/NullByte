using NullByte.Core.Gameplay.Activities;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

namespace NullByte.Presentation.Tests.Activities;

public sealed class ActivityRateTrackerTests
{
    [Fact]
    public void Observe_ConsecutiveSamples_ComputesDeltaRate()
    {
        var tracker = new ActivityRateTracker();
        var target = new ActivityTarget.Study("algorithms", "rothman-university");

        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(10), 20d);
        Assert.Null(tracker.Rate);

        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(15), 30d);
        Assert.Equal(2d, tracker.Rate!.Value, 6);
    }

    [Fact]
    public void Observe_WhilePaused_KeepsLastRate()
    {
        var tracker = new ActivityRateTracker();
        var target = new ActivityTarget.Study("algorithms", "rothman-university");
        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(1), 1d);
        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(2), 3d);

        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(2), 3d);

        Assert.Equal(2d, tracker.Rate!.Value, 6);
    }

    [Fact]
    public void Observe_ModeChange_ReflectsNextDelta()
    {
        var tracker = new ActivityRateTracker();
        var target = new ActivityTarget.Study("algorithms", "rothman-university");
        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(0), 0d);
        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(2), 4d);
        Assert.Equal(2d, tracker.Rate!.Value, 6);

        tracker.Observe(target, "hacking", TimeSpan.FromSeconds(3), 4.5d);

        Assert.Equal(0.5d, tracker.Rate!.Value, 6);
    }

    [Fact]
    public void Observe_TargetChange_ResetsRateUntilNextSample()
    {
        var tracker = new ActivityRateTracker();
        var first = new ActivityTarget.Study("algorithms", "rothman-university");
        var second = new ActivityTarget.Training("strength", "iron-gym");
        tracker.Observe(first, "hacking", TimeSpan.FromSeconds(0), 0d);
        tracker.Observe(first, "hacking", TimeSpan.FromSeconds(2), 4d);

        tracker.Observe(second, "strength", TimeSpan.FromSeconds(3), 3d);

        Assert.Null(tracker.Rate);
    }
}
