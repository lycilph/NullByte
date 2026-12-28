using NullByte.Core.Contracts;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Activities;

internal static class ActivityOperations
{
    public static CommandResult<TResult>? ValidateStart<TResult>(
        IGameContext context,
        ActivityMode mode)
    {
        if (context.Activities.IsActive)
        {
            return CommandResult<TResult>.Rejected(
                "activity-already-running",
                $"Stop the current {Describe(context.Activities.Target!)} before starting another activity.");
        }

        if (!Enum.IsDefined(mode))
            return CommandResult<TResult>.Rejected("activity-invalid", "That activity request is invalid.");

        return null;
    }

    public static void Start(IGameContext context, ActivityTarget target, ActivityMode mode, bool repeat = true)
    {
        context.Activities.Start(target, mode, repeat);
        context.Emit(new ActivityStarted(target, mode));
    }

    public static void Stop(IGameContext context, ActivityStopReason reason)
    {
        var target = context.Activities.Target
            ?? throw new InvalidOperationException("No activity is active.");
        context.Activities.Stop();
        context.Emit(new ActivityStopped(target, reason));
    }

    private static string Describe(ActivityTarget target) => target switch
    {
        ActivityTarget.Study => "study",
        ActivityTarget.Training => "training",
        ActivityTarget.FactionWork => "factionwork",
        ActivityTarget.CompanyWork => "companywork",
        ActivityTarget.Crime => "crime",
        _ => throw new InvalidOperationException("Unknown activity target.")
    };
}
