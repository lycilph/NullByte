using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.Terminal;
using System.Globalization;
using System.Reactive;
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
    private readonly IGame game;
    private readonly ITerminalSession terminalSession;
    private readonly CompositeDisposable subscriptions = new();
    private readonly Dispatcher dispatcher;
    private int isDisposed;

    public StatsViewModel(IGame game, ITerminalSession terminalSession)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminalSession);

        this.game = game;
        this.terminalSession = terminalSession;
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;

        var gameChanges = game.Views
            .Select(_ => Unit.Default);

        var terminalOutput = Observable
            .FromEvent<TerminalOutputEntry>(
                handler => terminalSession.OutputAdded += handler,
                handler => terminalSession.OutputAdded -= handler)
            .Select(_ => Unit.Default);

        subscriptions.Add(
            Observable.Merge(gameChanges, terminalOutput)
                .StartWith(Unit.Default)
                .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
                .Subscribe(
                    _ => Refresh(),
                    error => System.Diagnostics.Trace.TraceError(
                        "Workspace statistics stream failed: {0}", error)));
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

        subscriptions.Dispose();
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
}
