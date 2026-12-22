using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.Activities;

/// <summary>
/// Projects the active activity for presentation and owns the shared
/// focus/background/stop command state. Both shells bind to one instance.
/// </summary>
public sealed partial class ActivityPresenter : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable subscription;
    private (ActivityKind Kind, string PrimaryId, string SecondaryId, FactionWorkKind WorkKind)? signature;
    private int lookupVersion;
    private int disposed;

    public ActivityPresenter(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view)));
        Apply(game.Current);
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusCommand))]
    [NotifyCanExecuteChangedFor(nameof(BackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool HasActivity { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusCommand))]
    [NotifyCanExecuteChangedFor(nameof(BackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsBlocking { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusCommand))]
    public partial bool IsBackground { get; set; }

    [ObservableProperty]
    public partial string Heading { get; set; } = "FOCUSED · STUDY";

    [ObservableProperty]
    public partial string ActivityLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Details { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusCommand))]
    [NotifyCanExecuteChangedFor(nameof(BackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        lookupVersion++;
        subscription.Dispose();
    }

    private bool CanFocus() => HasActivity && IsBackground && !IsBusy;

    private bool CanAct() => HasActivity && !IsBusy;

    private bool CanBackground() => IsBlocking && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanFocus))]
    private Task FocusAsync() =>
        SubmitAsync(
            new SetActivityModeCommand(ActivityMode.Focused),
            "Unable to focus the activity.",
            CanFocus);

    [RelayCommand(CanExecute = nameof(CanBackground))]
    private Task BackgroundAsync() =>
        SubmitAsync(
            new SetActivityModeCommand(ActivityMode.Background),
            "Unable to switch to background mode.",
            CanBackground);

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task StopAsync() =>
        SubmitAsync(
            new StopActivityCommand(),
            "Unable to stop the activity.",
            CanAct);

    private async Task SubmitAsync(ICommand<bool> command, string fallbackMessage, Func<bool> canSubmit)
    {
        if (!canSubmit() || IsBusy)
            return;

        IsBusy = true;
        Status = string.Empty;
        try
        {
            var result = await game.SendAsync(command, Actor.Ui);
            if (!result.IsSuccess)
                Status = result.Message ?? fallbackMessage;
        }
        catch (Exception exception)
        {
            Status = exception.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void Apply(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var activity = view.Activity;
        HasActivity = activity is not null;
        if (activity is null)
        {
            lookupVersion++;
            signature = null;
            IsBlocking = false;
            IsBackground = false;
            Heading = "FOCUSED · STUDY";
            ActivityLabel = string.Empty;
            Details = string.Empty;
            Status = string.Empty;
            return;
        }

        IsBlocking = activity.Mode == ActivityMode.Focused;
        IsBackground = !IsBlocking;
        Heading = ActivityDisplay.Heading(activity.Kind);
        Details = ActivityDisplay.Details(activity);

        var current = activity.Kind == ActivityKind.FactionWork
            ? (activity.Kind, activity.FactionId, string.Empty, activity.WorkKind)
            : (activity.Kind, activity.CourseId, activity.FacilityId, activity.WorkKind);
        if (signature == current)
            return;

        signature = current;
        Status = string.Empty;
        if (activity.Kind == ActivityKind.FactionWork)
        {
            ActivityLabel = ActivityDisplay.FactionWorkLabel(activity.FactionId);
            var generation = ++lookupVersion;
            _ = ResolveFactionNameAsync(activity.FactionId, generation);
            return;
        }

        ActivityLabel = ActivityDisplay.StudyLabel(activity.CourseId, activity.FacilityId);
        var studyGeneration = ++lookupVersion;
        _ = ResolveStudyNamesAsync(activity.CourseId, activity.FacilityId, studyGeneration);
    }

    private async Task ResolveStudyNamesAsync(string courseId, string facilityId, int generation)
    {
        try
        {
            var names = await ActivityDisplay
                .ResolveStudyNamesAsync(game, courseId, facilityId, CancellationToken.None)
                .ConfigureAwait(false);
            dispatcher.Post(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || generation != lookupVersion)
                    return;

                ActivityLabel = ActivityDisplay.StudyLabel(names.CourseName, names.FacilityName);
            });
        }
        catch (Exception)
        {
            // The IDs remain as fallback labels when catalog lookup is unavailable.
        }
    }

    private async Task ResolveFactionNameAsync(string factionId, int generation)
    {
        try
        {
            var factionName = await ActivityDisplay
                .ResolveFactionNameAsync(game, factionId, CancellationToken.None)
                .ConfigureAwait(false);
            dispatcher.Post(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || generation != lookupVersion)
                    return;

                ActivityLabel = ActivityDisplay.FactionWorkLabel(factionName);
            });
        }
        catch (Exception)
        {
            // The faction ID remains as a fallback label when catalog lookup is unavailable.
        }
    }
}
