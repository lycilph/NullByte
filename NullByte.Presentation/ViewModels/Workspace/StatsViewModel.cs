using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Core.Persistence.Contracts;
using NullByte.Core.Persistence.Model;
using NullByte.Core.Terminal;
using NullByte.ViewModels.Workspace.Activities;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public sealed partial class StatsViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly IGameSaveCoordinator saveCoordinator;
    private IDisposable? gameSubscription;
    private readonly CompositeDisposable subscriptions = [];
    private readonly Dispatcher dispatcher;
    private IReadOnlyDictionary<string, SkillThresholdView> skillThresholds =
        new Dictionary<string, SkillThresholdView>(StringComparer.Ordinal);
    private string? requestedThresholdLevels;
    private (string Kind, string DefinitionId, string Lifecycle)? backgroundActivitySignature;
    private int isDisposed;

    internal static readonly string[] SkillNames =
    [
        "Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"
    ];

    public StatsViewModel(IGame game, ITerminalSession terminalSession, IGameSaveCoordinator saveCoordinator)
        : this(new GameSession(game), terminalSession, saveCoordinator)
    {
    }

    public StatsViewModel(IGameSession session, ITerminalSession terminalSession, IGameSaveCoordinator saveCoordinator)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(terminalSession);
        ArgumentNullException.ThrowIfNull(saveCoordinator);

        this.session = session;
        this.saveCoordinator = saveCoordinator;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        Skills = new ObservableCollection<SkillStatViewModel>(
            SkillNames.Select(name => new SkillStatViewModel(name)));

        var terminalOutput = Observable
            .FromEvent<TerminalOutputEntry>(
                handler => terminalSession.OutputAdded += handler,
                handler => terminalSession.OutputAdded -= handler)
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(_ => Refresh());

        subscriptions.Add(terminalOutput);
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public ObservableCollection<SkillStatViewModel> Skills { get; }

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    /// <summary>True while an activity runs in background mode; the focused dialog is closed then.</summary>
    [ObservableProperty]
    public partial bool IsBackgroundActivityVisible { get; set; }

    /// <summary>Display name of the background activity shown as the stats heading.</summary>
    [ObservableProperty]
    public partial string BackgroundActivityName { get; set; } = "";

    /// <summary>Live activity details shown only as a tooltip on the stats heading.</summary>
    [ObservableProperty]
    public partial string BackgroundActivityTooltip { get; set; } = "";

    [ObservableProperty]
    public partial bool IsQuickSaving { get; set; }

    [ObservableProperty]
    public partial string QuickSaveStatus { get; set; } = "";

    public bool CanQuickSave => !IsQuickSaving;

    partial void OnIsQuickSavingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanQuickSave));
        QuickSaveCommand.NotifyCanExecuteChanged();
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref isDisposed, 1) != 0)
            return;

        session.Changed -= OnSessionChanged;
        gameSubscription?.Dispose();
        subscriptions.Dispose();
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        if (dispatcher.CheckAccess())
            SubscribeToGame(game);
        else
            dispatcher.BeginInvoke(() =>
            {
                if (ReferenceEquals(session.Current, game))
                    SubscribeToGame(game);
            });
    }

    private void SubscribeToGame(IGame game)
    {
        if (!ReferenceEquals(session.Current, game))
            return;

        gameSubscription?.Dispose();
        skillThresholds = new Dictionary<string, SkillThresholdView>(StringComparer.Ordinal);
        requestedThresholdLevels = null;
        backgroundActivitySignature = null;
        IsBackgroundActivityVisible = false;
        BackgroundActivityName = "";
        BackgroundActivityTooltip = "";
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(
                _ => Refresh(),
                error => System.Diagnostics.Trace.TraceError(
                    "Workspace statistics stream failed: {0}", error));
        Refresh();
    }

    private void Refresh()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        var game = session.Current;
        var view = game.Current;
        MoneyDisplay = $"${view.PlayerMoney.ToString("N0", CultureInfo.CurrentCulture)}";
        ServerCount = view.DiscoveredServerCount;

        foreach (var skill in Skills)
        {
            var experience = view.SkillExperience.GetValueOrDefault(skill.Name);
            var level = view.SkillLevels.GetValueOrDefault(skill.Name, 1);
            skill.Update(level, experience, skillThresholds.GetValueOrDefault(skill.Name));
        }

        var levelsKey = string.Join(",", Skills.Select(skill =>
            view.SkillLevels.GetValueOrDefault(skill.Name, 1)));
        if (!string.Equals(requestedThresholdLevels, levelsKey, StringComparison.Ordinal))
        {
            requestedThresholdLevels = levelsKey;
            _ = LoadSkillThresholdsAsync(game);
        }

        RefreshBackgroundActivity(game, view);
    }

    private void RefreshBackgroundActivity(IGame game, GameDynamicView view)
    {
        var activity = view.Activity;
        IsBackgroundActivityVisible = activity is { Lifecycle: "Active", Mode: "Background" };
        if (activity is null || !IsBackgroundActivityVisible)
            return;

        BackgroundActivityTooltip = ActivityDisplayFormatter.Details(activity);
        var current = (activity.Kind, activity.DefinitionId, activity.Lifecycle);
        if (backgroundActivitySignature == current)
            return;

        backgroundActivitySignature = current;
        BackgroundActivityName = activity.DefinitionId;
        _ = LoadBackgroundActivityNameAsync(game);
    }

    /// <summary>
    /// Puts the background activity back into focused mode. The focused dialog
    /// opens from the resulting published view, keeping a single owner of the
    /// dialog lifecycle.
    /// </summary>
    [RelayCommand]
    private async Task FocusActivityAsync()
    {
        var game = session.Current;
        try
        {
            await game.SubmitAsync(
                new SetActivityModeCommand(ActivityAttentionMode.Focused),
                new Actor(ActorKind.Ui, string.Empty));
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not focus the background activity: {0}", exception);
        }
    }

    /// <summary>
    /// Saves the current game to the dedicated quick-save slot. This bypasses the
    /// manual save-slot name prompt and overwrites any previous quick save.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanQuickSave))]
    private async Task QuickSaveAsync()
    {
        IsQuickSaving = true;
        QuickSaveStatus = "";
        try
        {
            await saveCoordinator.SaveAsync(GameSaveSlotNames.QuickSave);
            QuickSaveStatus = "Quick saved.";
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Quick save failed: {0}", exception);
            QuickSaveStatus = $"Quick save failed: {exception.Message}";
        }
        finally
        {
            IsQuickSaving = false;
        }
    }

    private async Task LoadBackgroundActivityNameAsync(IGame game)
    {
        try
        {
            var state = await session.Queries.QueryAsync(new GetActivityStateQuery()).ConfigureAwait(false);
            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref isDisposed) == 0 && ReferenceEquals(session.Current, game))
                    BackgroundActivityName = state.DisplayName;
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not load the background activity name: {0}", exception);
        }
    }

    private async Task LoadSkillThresholdsAsync(IGame game)
    {
        try
        {
            var progress = await session.Queries.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false);
            if (Volatile.Read(ref isDisposed) != 0 || !ReferenceEquals(session.Current, game))
                return;

            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref isDisposed) != 0 || !ReferenceEquals(session.Current, game))
                    return;

                skillThresholds = progress.Skills.ToDictionary(item => item.Skill, StringComparer.Ordinal);
                foreach (var skill in Skills)
                {
                    var experience = game.Current.SkillExperience.GetValueOrDefault(skill.Name);
                    var level = game.Current.SkillLevels.GetValueOrDefault(skill.Name, 1);
                    skill.Update(level, experience, skillThresholds.GetValueOrDefault(skill.Name));
                }
            });
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError(
                "Could not load workspace skill progression thresholds: {0}", exception);
        }
    }
}

/// <summary>Bindable progress and tooltip information for one player skill.</summary>
public sealed partial class SkillStatViewModel : ObservableObject
{
    public SkillStatViewModel(string name) => Name = name;

    public string Name { get; }

    [ObservableProperty]
    public partial int Level { get; set; }

    [ObservableProperty]
    public partial double CurrentExperience { get; set; }

    [ObservableProperty]
    public partial double NextLevelExperience { get; set; }

    [ObservableProperty]
    public partial double RemainingExperience { get; set; }

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string Tooltip { get; set; } = "";

    public void Update(int level, double experience, SkillThresholdView? threshold)
    {
        Level = level;
        CurrentExperience = experience;

        if (threshold is null || threshold.Level != level)
        {
            NextLevelExperience = 0;
            RemainingExperience = 0;
            Progress = 0;
            Tooltip = $"{experience:N0} XP";
            return;
        }

        NextLevelExperience = threshold.ExperienceForNextLevel;
        RemainingExperience = Math.Max(0, threshold.ExperienceForNextLevel - experience);
        var levelSpan = threshold.ExperienceForNextLevel - threshold.ExperienceAtLevel;
        Progress = levelSpan > 0
            ? Math.Clamp((experience - threshold.ExperienceAtLevel) / levelSpan, 0, 1)
            : 0;
        Tooltip =
            $"Current experience: {CurrentExperience:N0} XP\n" +
            $"Experience needed for next level: {NextLevelExperience:N0} XP\n" +
            $"Remaining: {RemainingExperience:N0} XP";
    }
}
