namespace NullByte.Domain.Activities;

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
