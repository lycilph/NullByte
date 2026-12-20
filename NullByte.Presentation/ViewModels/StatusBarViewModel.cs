using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class StatusBarViewModel : ObservableObject, IDisposable
{
    private readonly IDisposable subscription;

    [ObservableProperty]
    public partial string PlayerStatus { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ClockStatus { get; set; } = string.Empty;

    public StatusBarViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        subscription = game.Views.Subscribe(view => dispatcher.Post(() => Apply(view.Player, game.Clock)));
        Apply(game.Current.Player, game.Clock);
    }

    public void Dispose() => subscription.Dispose();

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
