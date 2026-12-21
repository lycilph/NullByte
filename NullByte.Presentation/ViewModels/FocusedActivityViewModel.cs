using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class FocusedActivityViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly IDisposable subscription;
    private (ActivityKind Kind, string CourseId, string FacilityId)? signature;
    private int lookupVersion;
    private int disposed;

    public FocusedActivityViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view)));
        Apply(game.Current);
    }

    public event Action<bool>? BlockingChanged;

    public string Heading => "FOCUSED · STUDY";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsBlocking { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BackgroundCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopCommand))]
    public partial bool IsBusy { get; set; }

    [ObservableProperty]
    public partial string CourseName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FacilityName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActivityLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Details { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        lookupVersion++;
        subscription.Dispose();
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task BackgroundAsync() =>
        SubmitAsync(new SetActivityModeCommand(ActivityMode.Background), "Unable to switch to background mode.");

    [RelayCommand(CanExecute = nameof(CanAct))]
    private Task StopAsync() =>
        SubmitAsync(new StopActivityCommand(), "Unable to stop the activity.");

    private bool CanAct() => IsBlocking && !IsBusy;

    private void Apply(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var activity = view.Activity;
        if (activity is null || activity.Mode != ActivityMode.Focused)
        {
            lookupVersion++;
            signature = null;
            IsBlocking = false;
            CourseName = string.Empty;
            FacilityName = string.Empty;
            ActivityLabel = string.Empty;
            Details = string.Empty;
            Status = string.Empty;
            return;
        }

        IsBlocking = true;
        Details = string.Create(
            CultureInfo.InvariantCulture,
            $"{FormatElapsed(activity.Elapsed)} elapsed · ${activity.MoneySpent:N2} tuition · {activity.HackingExperienceGained:0.##} Hacking XP");

        var current = (activity.Kind, activity.CourseId, activity.FacilityId);
        if (signature == current)
            return;

        signature = current;
        Status = string.Empty;
        CourseName = activity.CourseId;
        FacilityName = activity.FacilityId;
        UpdateActivityLabel();
        var generation = ++lookupVersion;
        _ = ResolveNamesAsync(activity.CourseId, activity.FacilityId, generation);
    }

    private async Task ResolveNamesAsync(string courseId, string facilityId, int generation)
    {
        try
        {
            var catalog = await game.QueryAsync(new GetStudyCatalogQuery()).ConfigureAwait(false);
            var courseName = catalog.Courses.FirstOrDefault(course =>
                    string.Equals(course.Id, courseId, StringComparison.OrdinalIgnoreCase))?.Name
                ?? courseId;
            var facilityName = catalog.Facilities.FirstOrDefault(facility =>
                    string.Equals(facility.Id, facilityId, StringComparison.OrdinalIgnoreCase))?.Name
                ?? facilityId;
            dispatcher.Post(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || generation != lookupVersion)
                    return;

                CourseName = courseName;
                FacilityName = facilityName;
                UpdateActivityLabel();
            });
        }
        catch (Exception)
        {
            // The IDs remain as fallback labels when catalog lookup is unavailable.
        }
    }

    private void UpdateActivityLabel() =>
        ActivityLabel = CourseName.Length > 0 && FacilityName.Length > 0
            ? $"{CourseName} at {FacilityName}"
            : CourseName;

    private async Task SubmitAsync(ICommand<bool> command, string fallbackMessage)
    {
        if (!CanAct())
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

    partial void OnIsBlockingChanged(bool value) => BlockingChanged?.Invoke(value);

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
