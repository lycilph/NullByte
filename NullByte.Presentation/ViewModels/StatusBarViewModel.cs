using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class StatusBarViewModel : ObservableObject, IDisposable
{
    private readonly ViewProjection projection;

    [ObservableProperty]
    public partial string PlayerStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ClockStatus { get; set; } = string.Empty;

    public StatusBarViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        projection = ViewProjection.Bind(
            game,
            dispatcher,
            view => (Player: view.Player, Clock: game.Clock),
            state => Apply(state.Player, state.Clock));
    }

    public void Dispose() => projection.Dispose();

    private void Apply(PlayerView player, GameClock clock)
    {
        PlayerStatus = string.Create(
            CultureInfo.InvariantCulture,
            $"${player.Money:N2} | {player.CurrentServer}:{FormatPath(player.CurrentDirectory)} | Hacking {player.HackingLevel} ({player.HackingExperience:0.0} XP)");

        var rate = clock.IsPaused ? "Paused" : string.Create(CultureInfo.InvariantCulture, $"{clock.Speed:0.##}x");
        ClockStatus = $"{rate} | {FormatElapsed(clock.Elapsed)}";
    }

    private static string FormatPath(string path) => path.Length == 0 ? "/" : "/" + path;

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
