using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class EnhancedStatsViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly IDispatcher dispatcher;
    private readonly ISaveGameService? saves;
    private readonly IDisposable subscription;
    private (ActivityKind Kind, string PrimaryId, string SecondaryId, FactionWorkKind WorkKind)? activitySignature;
    private int lookupVersion;
    private int disposed;

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial int HackingLevel { get; set; } = 1;

    [ObservableProperty]
    public partial double HackingExperience { get; set; }

    [ObservableProperty]
    public partial double HackingProgress { get; set; }

    [ObservableProperty]
    public partial string HackingDisplay { get; set; } = "Level 1 · 0.0 XP";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusActivityCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopActivityCommand))]
    public partial bool HasActivity { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusActivityCommand))]
    public partial bool IsBackgroundActivity { get; set; }

    [ObservableProperty]
    public partial string ActivityName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActivityDetails { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(FocusActivityCommand))]
    [NotifyCanExecuteChangedFor(nameof(StopActivityCommand))]
    public partial bool IsActivityBusy { get; set; }

    [ObservableProperty]
    public partial string ActivityStatus { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(QuickSaveCommand))]
    public partial bool IsQuickSaving { get; set; }

    [ObservableProperty]
    public partial string QuickSaveStatus { get; set; } = string.Empty;

    public EnhancedStatsViewModel(
        IGame game,
        IDispatcher dispatcher,
        ISaveGameService? saves = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        this.dispatcher = dispatcher;
        this.saves = saves;
        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view)));
        Apply(game.Current);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;
        lookupVersion++;
        subscription.Dispose();
    }

    private bool CanFocusActivity() => HasActivity && IsBackgroundActivity && !IsActivityBusy;

    private bool CanStopActivity() => HasActivity && !IsActivityBusy;

    private bool CanQuickSave() => !IsQuickSaving && saves is not null;

    [RelayCommand(CanExecute = nameof(CanFocusActivity))]
    private Task FocusActivityAsync() =>
        SubmitActivityAsync(
            new SetActivityModeCommand(ActivityMode.Focused),
            "Unable to focus the activity.");

    [RelayCommand(CanExecute = nameof(CanStopActivity))]
    private Task StopActivityAsync() =>
        SubmitActivityAsync(
            new StopActivityCommand(),
            "Unable to stop the activity.");

    [RelayCommand(CanExecute = nameof(CanQuickSave))]
    private async Task QuickSaveAsync()
    {
        if (saves is null || IsQuickSaving)
            return;

        IsQuickSaving = true;
        QuickSaveStatus = string.Empty;
        try
        {
            await saves.SaveAsync(game, SaveGameService.DefaultSlot);
            QuickSaveStatus = "Quick saved.";
        }
        catch (Exception exception)
        {
            QuickSaveStatus = $"Quick save failed: {exception.Message}";
        }
        finally
        {
            IsQuickSaving = false;
        }
    }

    private async Task SubmitActivityAsync(ICommand<bool> command, string fallbackMessage)
    {
        if (IsActivityBusy)
            return;

        IsActivityBusy = true;
        ActivityStatus = string.Empty;
        try
        {
            var result = await game.SendAsync(command, Actor.Ui);
            if (!result.IsSuccess)
                ActivityStatus = result.Message ?? fallbackMessage;
        }
        catch (Exception exception)
        {
            ActivityStatus = exception.Message;
        }
        finally
        {
            IsActivityBusy = false;
        }
    }

    private void Apply(GameView view)
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        MoneyDisplay = string.Create(CultureInfo.InvariantCulture, $"${view.Player.Money:N2}");
        ServerCount = view.Player.DiscoveredServerCount;
        HackingLevel = view.Player.HackingLevel;
        HackingExperience = view.Player.HackingExperience;
        var span = view.Player.HackingExperienceForNextLevel - view.Player.HackingLevelStartExperience;
        HackingProgress = span > 0d
            ? Math.Clamp(
                (view.Player.HackingExperience - view.Player.HackingLevelStartExperience) / span,
                0d,
                1d)
            : 0d;
        HackingDisplay = string.Create(
            CultureInfo.InvariantCulture,
            $"Level {view.Player.HackingLevel} · {view.Player.HackingExperience:0.0} XP");
        ApplyActivity(view.Activity);
    }

    private void ApplyActivity(ActivityView? activity)
    {
        HasActivity = activity is not null;
        if (activity is null)
        {
            lookupVersion++;
            activitySignature = null;
            IsBackgroundActivity = false;
            ActivityName = string.Empty;
            ActivityDetails = string.Empty;
            ActivityStatus = string.Empty;
            return;
        }

        IsBackgroundActivity = activity.Mode == ActivityMode.Background;
        ActivityDetails = activity.Kind == ActivityKind.FactionWork
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{FormatElapsed(activity.Elapsed)} elapsed · {activity.FactionReputationGained:0.##} reputation · {activity.HackingExperienceGained:0.##} Hacking XP")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{FormatElapsed(activity.Elapsed)} elapsed · ${activity.MoneySpent:N2} tuition · {activity.HackingExperienceGained:0.##} Hacking XP");

        var current = activity.Kind == ActivityKind.FactionWork
            ? (activity.Kind, activity.FactionId, string.Empty, activity.WorkKind)
            : (activity.Kind, activity.CourseId, activity.FacilityId, activity.WorkKind);
        if (activitySignature == current)
            return;

        activitySignature = current;
        ActivityStatus = string.Empty;
        if (activity.Kind == ActivityKind.FactionWork)
        {
            ActivityName = $"Hacking work for {activity.FactionId}";
            var generation = ++lookupVersion;
            _ = ResolveFactionNameAsync(activity.FactionId, generation);
            return;
        }

        ActivityName = activity.CourseId;
        var studyGeneration = ++lookupVersion;
        _ = ResolveStudyNamesAsync(activity.CourseId, activity.FacilityId, studyGeneration);
    }

    private async Task ResolveStudyNamesAsync(string courseId, string facilityId, int generation)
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
                ActivityName = facilityName.Length > 0 ? $"{courseName} at {facilityName}" : courseName;
            });
        }
        catch (Exception)
        {
            // IDs remain as fallback labels when catalog lookup is unavailable.
        }
    }

    private async Task ResolveFactionNameAsync(string factionId, int generation)
    {
        try
        {
            var view = await game.QueryAsync(new GetFactionsQuery()).ConfigureAwait(false);
            var factionName = view.Factions.FirstOrDefault(faction =>
                    string.Equals(faction.Id, factionId, StringComparison.OrdinalIgnoreCase))?.Name
                ?? factionId;
            dispatcher.Post(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || generation != lookupVersion)
                    return;
                ActivityName = $"Hacking work for {factionName}";
            });
        }
        catch (Exception)
        {
            // The faction ID remains as a fallback label when catalog lookup is unavailable.
        }
    }

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
