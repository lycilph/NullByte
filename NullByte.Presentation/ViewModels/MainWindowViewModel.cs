using System.Collections.ObjectModel;
using System.Globalization;
using System.Reactive.Disposables;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Views;
using NullByte.Presentation.Terminal;

namespace NullByte.Presentation.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly CommandTerminal terminal;
    private readonly SynchronizationContext? synchronizationContext;
    private readonly CompositeDisposable subscriptions = new();

    [ObservableProperty]
    private string input = string.Empty;

    [ObservableProperty]
    private string playerStatus = string.Empty;

    [ObservableProperty]
    private string clockStatus = string.Empty;

    [ObservableProperty]
    private string operationsText = string.Empty;

    public MainWindowViewModel(IGame game, CommandTerminal terminal)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        this.game = game;
        this.terminal = terminal;
        synchronizationContext = SynchronizationContext.Current;

        Lines.Add(new TerminalEntry("NullByte terminal ready. Type 'help' for commands.", TerminalEntryKind.System));
        subscriptions.Add(game.Views.Subscribe(view => Post(() => ApplyView(view))));
        subscriptions.Add(terminal.Notifications.Subscribe(entry => Post(() => Lines.Add(entry))));
        ApplyView(game.Current);
    }

    public ObservableCollection<TerminalEntry> Lines { get; } = [];

    public void Dispose() => subscriptions.Dispose();

    [RelayCommand]
    private async Task SubmitAsync()
    {
        var text = Input;
        if (string.IsNullOrWhiteSpace(text))
            return;

        Input = string.Empty;
        Lines.Add(new TerminalEntry($"> {text}", TerminalEntryKind.Input));
        try
        {
            var entries = await terminal.ExecuteAsync(text);
            foreach (var entry in entries)
                Lines.Add(entry);
        }
        catch (Exception exception)
        {
            Lines.Add(new TerminalEntry(exception.Message, TerminalEntryKind.Error));
        }
    }

    private void ApplyView(GameView view)
    {
        var player = view.Player;
        PlayerStatus = string.Create(
            CultureInfo.InvariantCulture,
            $"${player.Money:N2} | {player.CurrentServer}:{FormatPath(player.CurrentDirectory)} | Hacking {player.HackingLevel} ({player.HackingExperience:0.0} XP)");

        var clock = game.Clock;
        var rate = clock.IsPaused ? "Paused" : string.Create(CultureInfo.InvariantCulture, $"{clock.Speed:0.##}x");
        ClockStatus = $"{rate} | {FormatElapsed(clock.Elapsed)}";

        OperationsText = view.Operations.Active.IsDefaultOrEmpty
            ? "No active operations"
            : string.Join(Environment.NewLine, view.Operations.Active.Select(operation =>
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"#{operation.Id} {operation.Type} {operation.TargetHostname} ({operation.Threads} threads) " +
                    $"{operation.Elapsed.TotalSeconds:0.0}s / {operation.Duration.TotalSeconds:0.0}s ({operation.Progress * 100:0}%)")));
    }

    private void Post(Action action)
    {
        if (synchronizationContext is null)
            action();
        else
            synchronizationContext.Post(_ => action(), null);
    }

    private static string FormatPath(string path) => path.Length == 0 ? "/" : "/" + path;

    private static string FormatElapsed(TimeSpan elapsed) =>
        elapsed.TotalHours >= 1
            ? elapsed.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture)
            : elapsed.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
}
