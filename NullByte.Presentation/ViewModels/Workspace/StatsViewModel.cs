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
public partial class StatsViewModel : ObservableObject
{
    private readonly IGame game;
    private readonly Dispatcher dispatcher;

    public StatsViewModel(IGame game, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.game = game;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        terminalSession.OutputAdded += OnTerminalOutputAdded;
        game.Views.Subscribe(new GameViewObserver(OnGameViewChanged));
        Refresh();
    }

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00:00";

    private void OnTerminalOutputAdded(TerminalOutputEntry entry) => Refresh();

    private void OnGameViewChanged(GameView view)
    {
        // Game snapshots are delivered on a background worker. Keep all view-model
        // notifications on the WPF dispatcher.
        dispatcher.BeginInvoke(new Action(Refresh));
    }

    private void Refresh()
    {
        var view = game.Current;
        MoneyDisplay = $\"${view.PlayerMoney.ToString("N0", CultureInfo.CurrentCulture)}\";
        ServerCount = view.Servers.Length;
        ElapsedTimeDisplay = game.Clock.SimulationTime.ToString(@"hh\\:mm\\:ss");
    }

    private sealed class GameViewObserver(Action<GameView> onNext) : IObserver<GameView>
    {
        public void OnNext(GameView value) => onNext(value);

        public void OnError(Exception error) { }

        public void OnCompleted() { }
    }
}
