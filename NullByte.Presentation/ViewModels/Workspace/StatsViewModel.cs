using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Terminal;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public sealed partial class StatsViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private IDisposable? gameSubscription;
    private readonly CompositeDisposable subscriptions = [];
    private readonly Dispatcher dispatcher;
    private IReadOnlyDictionary<string, SkillThresholdView> skillThresholds =
        new Dictionary<string, SkillThresholdView>(StringComparer.Ordinal);
    private bool thresholdQueryPending;
    private int isDisposed;

    private static readonly string[] SkillNames =
    [
        "Hacking", "Strength", "Defense", "Dexterity", "Agility", "Charisma"
    ];

    public StatsViewModel(IGame game, ITerminalSession terminalSession)
        : this(new GameSession(game), terminalSession)
    {
    }

    public StatsViewModel(IGameSession session, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.session = session;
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

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00:00";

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
        thresholdQueryPending = false;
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
        ElapsedTimeDisplay = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");

        foreach (var skill in Skills)
        {
            var experience = view.SkillExperience.GetValueOrDefault(skill.Name);
            var level = view.SkillLevels.GetValueOrDefault(skill.Name, 1);
            skill.Update(level, experience, skillThresholds.GetValueOrDefault(skill.Name));
        }

        if (!thresholdQueryPending && Skills.Any(skill =>
                !skillThresholds.TryGetValue(skill.Name, out var threshold) ||
                threshold.Level != skill.Level))
        {
            _ = LoadSkillThresholdsAsync(game);
        }
    }

    private async Task LoadSkillThresholdsAsync(IGame game)
    {
        thresholdQueryPending = true;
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
        finally
        {
            thresholdQueryPending = false;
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
