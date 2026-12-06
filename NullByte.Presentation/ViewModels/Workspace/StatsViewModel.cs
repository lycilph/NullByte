using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using System.Globalization;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation projection of the active game session's headline statistics.
/// </summary>
public partial class StatsViewModel : ObservableObject
{
    private readonly IGame game;

    public StatsViewModel(IGame game, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.game = game;
        terminalSession.OutputAdded += OnTerminalOutputAdded;
        Refresh();
    }

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0";

    [ObservableProperty]
    public partial int ServerCount { get; set; }

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00:00";

    private void OnTerminalOutputAdded(TerminalOutputEntry entry) => Refresh();

    private void Refresh()
    {
        var view = game.Current;
        MoneyDisplay = $"${view.PlayerMoney.ToString("N0", CultureInfo.CurrentCulture)}";
        ServerCount = view.Servers.Length;
        ElapsedTimeDisplay = game.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
    }
}
