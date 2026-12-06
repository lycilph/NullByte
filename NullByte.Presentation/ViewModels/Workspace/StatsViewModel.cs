using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using System.Globalization;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public partial class StatsViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly Dispatcher dispatcher;
    private readonly IDisposable viewSubscription;
    private readonly ITerminalSession terminalSession;
    private int isDisposed;

    public StatsViewModel(IGame game, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.game = game;
        this.terminalSession = terminalSession;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        terminalSession.OutputAdded += OnTerminalOutputAdded;
        viewSubscription = game.Views.Subscribe(new GameViewObserver(OnGameViewChanged));
        Refresh();
    }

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

        terminalSession.OutputAdded -= OnTerminalOutputAdded;
        viewSubscription.Dispose();
    }

    private void OnTerminalOutputAdded(TerminalOutputEntry entry) => Refresh();

    private void OnGameViewChanged(GameView view)
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        // Game snapshots are delivered on a background worker. Keep all view-model
        // notifications on the WPF dispatcher.
        dispatcher.BeginInvoke(new Action(Refresh));
    }

    private void Refresh()
    {
        if (Volatile.Read(ref isDisposed) != 0)
            return;

        var view = game.Current;
        MoneyDisplay = $"${view.PlayerMoney.ToString("N0", CultureInfo.CurrentCulture)}";
        ServerCount = view.Servers.Length;
        ElapsedTimeDisplay = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
    }

    private sealed class GameViewObserver(Action<GameView> onNext) : IObserver<GameView>
    {
        public void OnNext(GameView value) => onNext(value);

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }
}
