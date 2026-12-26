using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;

namespace NullByte.Presentation.Activities;

/// <summary>
/// Projects the active activity for presentation and owns the shared
/// focus/background/stop command state. Both shells bind to one instance.
/// </summary>
public sealed partial class ActivityPresenter : ObservableObject, IDisposable
{
    private readonly IGame game;
    private ViewProjection? projection;
    private ActivityTarget? signature;
    private int lookupVersion;

    public ActivityPresenter(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
        // Bind applies Current before the field assignment completes, so async name
        // lookups are started only after the projection lifetime is available.
        if (game.Current.Activity is { } activity)
            StartNameLookup(activity.Target);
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
        lookupVersion++;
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
        Heading = ActivityDisplay.Heading(activity.Target);
        Details = ActivityDisplay.Details(activity);

        var target = activity.Target;
        if (signature == target)
            return;

        signature = target;
        Status = string.Empty;
        ActivityLabel = target switch
        {
            ActivityTarget.FactionWork faction => ActivityDisplay.FactionWorkLabel(faction.FactionId),
            ActivityTarget.CompanyWork company => ActivityDisplay.CompanyWorkLabel(company.RankId, company.CompanyId),
            ActivityTarget.Crime crime => ActivityDisplay.CrimeLabel(crime.CrimeId),
            ActivityTarget.Study study => ActivityDisplay.StudyLabel(study.CourseId, study.FacilityId),
            _ => throw new InvalidOperationException("Unknown activity target.")
        };
        if (projection is not null)
            StartNameLookup(target);
    }

    private void StartNameLookup(ActivityTarget target)
    {
        var generation = ++lookupVersion;
        switch (target)
        {
            case ActivityTarget.FactionWork faction:
                _ = ResolveFactionNameAsync(faction.FactionId, generation);
                return;
            case ActivityTarget.CompanyWork company:
                _ = ResolveCompanyNamesAsync(company.CompanyId, company.RankId, generation);
                return;
            case ActivityTarget.Crime crime:
                _ = ResolveCrimeNameAsync(crime.CrimeId, generation);
                return;
            case ActivityTarget.Study study:
                _ = ResolveStudyNamesAsync(study.CourseId, study.FacilityId, generation);
                return;
            default:
                throw new InvalidOperationException("Unknown activity target.");
        }
    }

    private async Task ResolveStudyNamesAsync(string courseId, string facilityId, int generation)
    {
        try
        {
            var names = await ActivityDisplay
                .ResolveStudyNamesAsync(game, courseId, facilityId, CancellationToken.None)
                .ConfigureAwait(false);
            projection?.TryPost(() =>
            {
                if (generation != lookupVersion)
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
            projection?.TryPost(() =>
            {
                if (generation != lookupVersion)
                    return;

                ActivityLabel = ActivityDisplay.FactionWorkLabel(factionName);
            });
        }
        catch (Exception)
        {
            // The faction ID remains as a fallback label when catalog lookup is unavailable.
        }
    }

    private async Task ResolveCompanyNamesAsync(string companyId, string rankId, int generation)
    {
        try
        {
            var names = await ActivityDisplay
                .ResolveCompanyNamesAsync(game, companyId, rankId, CancellationToken.None)
                .ConfigureAwait(false);
            projection?.TryPost(() =>
            {
                if (generation != lookupVersion)
                    return;

                ActivityLabel = ActivityDisplay.CompanyWorkLabel(names.RankName, names.CompanyName);
            });
        }
        catch (Exception)
        {
            // The IDs remain as fallback labels when catalog lookup is unavailable.
        }
    }

    private async Task ResolveCrimeNameAsync(string crimeId, int generation)
    {
        try
        {
            var crimeName = await ActivityDisplay
                .ResolveCrimeNameAsync(game, crimeId, CancellationToken.None)
                .ConfigureAwait(false);
            projection?.TryPost(() =>
            {
                if (generation != lookupVersion)
                    return;

                ActivityLabel = ActivityDisplay.CrimeLabel(crimeName);
            });
        }
        catch (Exception)
        {
            // The crime ID remains as a fallback label when catalog lookup is unavailable.
        }
    }
}
