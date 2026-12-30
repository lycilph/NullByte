using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Infrastructure;

namespace NullByte.Presentation.Shared.Activities;

/// <summary>
/// Projects the active activity for presentation and owns the shared
/// focus/background/stop command state. Both shells bind to one instance.
/// </summary>
public sealed partial class ActivityPresenter : ObservableObject, IDisposable
{
    private readonly IGame game;
    private ViewProjection? projection;
    private ActivityTarget? projectedTarget;

    public ActivityPresenter(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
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
    public partial ActivityTarget? Target { get; private set; }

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
        projection?.Dispose();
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
        var activity = view.Activity;
        HasActivity = activity is not null;
        if (activity is null)
        {
            projectedTarget = null;
            IsBlocking = false;
            IsBackground = false;
            Target = null;
            Heading = "FOCUSED · STUDY";
            ActivityLabel = string.Empty;
            Details = string.Empty;
            Status = string.Empty;
            return;
        }

        Target = activity.Target;
        IsBlocking = activity.Mode == ActivityMode.Focused;
        IsBackground = !IsBlocking;
        Heading = ActivityDisplay.Heading(activity.Target, activity.Mode);
        ActivityLabel = ActivityDisplay.Label(activity);
        Details = ActivityDisplay.Details(activity);

        if (projectedTarget == activity.Target)
            return;

        projectedTarget = activity.Target;
        Status = string.Empty;
    }
}
