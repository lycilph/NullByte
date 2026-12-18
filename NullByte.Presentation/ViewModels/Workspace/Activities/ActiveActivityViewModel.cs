using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Presentation.Services;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace.Activities;

/// <summary>
/// The focused-activity dialog projection: the running activity while it is in
/// focused mode, with stop and background controls. The dialog is shown exactly
/// while the published view reports an active activity in focused mode, so mode
/// changes from any actor (pages, stats, terminal, scripts) open or close it.
/// It also shows a compact overview of the player's money and of the skills the
/// running activity trains.
/// </summary>
public sealed partial class ActiveActivityViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly IActiveActivityDialogService dialogService;
    private readonly Dispatcher dispatcher;
    private readonly SemaphoreSlim dialogGate = new(1, 1);
    private IDisposable? subscription;
    private (string Kind, string DefinitionId, string Lifecycle)? signature;
    private readonly Dictionary<string, SkillStatViewModel> skillStats =
        StatsViewModel.SkillNames.ToDictionary(name => name, name => new SkillStatViewModel(name), StringComparer.Ordinal);
    private IReadOnlyDictionary<string, SkillThresholdView> skillThresholds =
        new Dictionary<string, SkillThresholdView>(StringComparer.Ordinal);
    private string? requestedThresholdLevels;
    private ImmutableArray<string> affectedSkills = [];
    private bool shouldShowDialog;
    private bool isDialogShown;
    private int dialogGeneration;
    private int disposed;

    public ActiveActivityViewModel(IGameSession session, IActiveActivityDialogService dialogService)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
        Bind(session.Current);
    }

    [ObservableProperty] public partial bool IsRunning { get; set; }
    [ObservableProperty] public partial bool IsFocused { get; set; }
    [ObservableProperty] public partial bool IsBackground { get; set; }
    [ObservableProperty] public partial bool ShowProgressBar { get; set; }
    [ObservableProperty] public partial double ProgressValue { get; set; }
    [ObservableProperty] public partial string Heading { get; set; } = "";
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Details { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial string MoneyDisplay { get; set; } = "$0";

    /// <summary>The skills the running activity trains, with level and progress.</summary>
    public ObservableCollection<SkillStatViewModel> Skills { get; } = [];

    public bool HasSkills => Skills.Count > 0;

    internal bool IsDialogShown => isDialogShown;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        subscription?.Dispose();
        subscription = null;
        shouldShowDialog = false;
        if (isDialogShown)
        {
            isDialogShown = false;
            Interlocked.Increment(ref dialogGeneration);
            _ = dialogService.HideAsync();
        }
    }

    [RelayCommand]
    private Task StopAsync() => SubmitAsync(new StopActivityCommand());

    [RelayCommand]
    private Task BackgroundAsync() =>
        SubmitAsync(new SetActivityModeCommand(ActivityAttentionMode.Background));

    internal void Apply(GameDynamicView view)
    {
        if (view.Activity is not { } activity)
        {
            IsRunning = false;
            IsFocused = false;
            IsBackground = false;
            Heading = "";
            Name = "";
            Details = "";
            ProgressValue = 0;
            ShowProgressBar = false;
            signature = null;
            SetAffectedSkills([]);
            SetShouldShowDialog(false);
            return;
        }

        IsRunning = activity.Lifecycle == "Active";
        IsFocused = activity.Mode == "Focused";
        IsBackground = activity.Mode == "Background";
        Heading = ActivityDisplayFormatter.Heading(activity);
        ShowProgressBar = activity.Kind == "Crime";
        ProgressValue = activity.Progress;
        Details = ActivityDisplayFormatter.Details(activity);

        var current = (activity.Kind, activity.DefinitionId, activity.Lifecycle);
        if (signature != current)
        {
            signature = current;
            Name = activity.DefinitionId;
            SetAffectedSkills([]);
            _ = LoadNameAsync(session.Current);
        }

        RefreshOverview(view);
        SetShouldShowDialog(IsRunning && IsFocused);
    }

    private void RefreshOverview(GameDynamicView view)
    {
        MoneyDisplay = $"${view.PlayerMoney.ToString("N0", CultureInfo.CurrentCulture)}";

        foreach (var skill in Skills)
        {
            skill.Update(
                view.SkillLevels.GetValueOrDefault(skill.Name, 1),
                view.SkillExperience.GetValueOrDefault(skill.Name),
                skillThresholds.GetValueOrDefault(skill.Name));
        }

        var levelsKey = string.Join(",", StatsViewModel.SkillNames.Select(name =>
            view.SkillLevels.GetValueOrDefault(name, 1)));
        if (!string.Equals(requestedThresholdLevels, levelsKey, StringComparison.Ordinal))
        {
            requestedThresholdLevels = levelsKey;
            _ = LoadSkillThresholdsAsync(session.Current);
        }
    }

    /// <summary>Shows exactly the given skills, in the standard skill order, keeping unchanged entries in place.</summary>
    private void SetAffectedSkills(ImmutableArray<string> names)
    {
        if (affectedSkills.SequenceEqual(names, StringComparer.Ordinal))
            return;

        affectedSkills = names;
        Skills.Clear();
        foreach (var name in StatsViewModel.SkillNames)
        {
            if (names.Contains(name, StringComparer.Ordinal))
                Skills.Add(skillStats[name]);
        }

        RefreshOverview(session.Current.Current);
        OnPropertyChanged(nameof(HasSkills));
    }

    private void SetShouldShowDialog(bool shouldShow)
    {
        if (shouldShowDialog == shouldShow) return;
        shouldShowDialog = shouldShow;
        _ = SyncDialogAsync();
    }

    private async Task SyncDialogAsync()
    {
        await dialogGate.WaitAsync();
        try
        {
            if (Volatile.Read(ref disposed) != 0) return;

            if (shouldShowDialog && !isDialogShown)
            {
                isDialogShown = true;
                var generation = Interlocked.Increment(ref dialogGeneration);
                _ = ShowDialogTrackedAsync(generation);
            }
            else if (!shouldShowDialog && isDialogShown)
            {
                isDialogShown = false;
                await dialogService.HideAsync();
            }
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not update the focused activity dialog: {0}", exception);
        }
        finally
        {
            dialogGate.Release();
        }
    }

    private async Task ShowDialogTrackedAsync(int generation)
    {
        var completedNormally = false;
        try
        {
            await dialogService.ShowAsync(this);
            completedNormally = true;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not show the focused activity dialog: {0}", exception);
        }
        finally
        {
            if (generation == Volatile.Read(ref dialogGeneration))
            {
                isDialogShown = false;
                // A normally completed show means the dialog was hidden; re-sync in
                // case the activity became focused again meanwhile. A faulted show
                // is not retried here so a broken dialog host cannot spin.
                if (completedNormally && shouldShowDialog && Volatile.Read(ref disposed) == 0)
                    _ = SyncDialogAsync();
            }
        }
    }

    private async Task LoadNameAsync(IGame game)
    {
        try
        {
            var state = await session.Queries.QueryAsync(new GetActivityStateQuery()).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                    return;

                Name = state.DisplayName;
                SetAffectedSkills(state.AffectedSkills.IsDefault ? [] : state.AffectedSkills);
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not load the activity name: {0}", exception);
        }
    }

    private async Task LoadSkillThresholdsAsync(IGame game)
    {
        try
        {
            var progress = await session.Queries.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                    return;

                skillThresholds = progress.Skills.ToDictionary(item => item.Skill, StringComparer.Ordinal);
                RefreshOverview(game.Current);
            });
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Could not load focused activity skill progression thresholds: {0}", exception);
        }
    }

    private async Task SubmitAsync(ICommand<string> command)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(command, new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current)) return;
            Status = result.IsSuccess ? "" : result.Message ?? "The request was rejected.";
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0) return;
        if (dispatcher.CheckAccess()) Bind(game);
        else _ = dispatcher.BeginInvoke(() => Bind(game));
    }

    private void Bind(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;

        subscription?.Dispose();
        signature = null;
        skillThresholds = new Dictionary<string, SkillThresholdView>(StringComparer.Ordinal);
        requestedThresholdLevels = null;
        SetAffectedSkills([]);
        subscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(Apply, error => System.Diagnostics.Trace.TraceError("Focused activity dialog view stream failed: {0}", error));
        Apply(game.Current);
    }
}
