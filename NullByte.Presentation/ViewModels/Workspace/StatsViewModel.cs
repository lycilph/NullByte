using System.Globalization;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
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
    private int isDisposed;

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

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial int HackingLevel { get; set; }

    [ObservableProperty]
    public partial int StrengthLevel { get; set; }

    [ObservableProperty]
    public partial int DefenseLevel { get; set; }

    [ObservableProperty]
    public partial int DexterityLevel { get; set; }

    [ObservableProperty]
    public partial int AgilityLevel { get; set; }

    [ObservableProperty]
    public partial int CharismaLevel { get; set; }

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
        HackingLevel = view.SkillLevels.GetValueOrDefault("Hacking", 1);
        StrengthLevel = view.SkillLevels.GetValueOrDefault("Strength", 1);
        DefenseLevel = view.SkillLevels.GetValueOrDefault("Defense", 1);
        DexterityLevel = view.SkillLevels.GetValueOrDefault("Dexterity", 1);
        AgilityLevel = view.SkillLevels.GetValueOrDefault("Agility", 1);
        CharismaLevel = view.SkillLevels.GetValueOrDefault("Charisma", 1);
        ElapsedTimeDisplay = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
    }
}
