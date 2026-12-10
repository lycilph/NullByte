using System.Reactive.Linq;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.ViewModels.Workspace;

/// <summary>Tracks the elapsed simulation time of the active game session.</summary>
internal sealed class WorkspaceSessionTimeDisplay : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private int disposed;

    public WorkspaceSessionTimeDisplay(IGameSession session, Dispatcher dispatcher)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        this.dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    public string Display { get; private set; } = "00:00:00";

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0)
            return;

        session.Changed -= OnSessionChanged;
        gameSubscription?.Dispose();
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0)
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
        if (!ReferenceEquals(session.Current, game) || Volatile.Read(ref disposed) != 0)
            return;

        gameSubscription?.Dispose();
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(
                _ => Refresh(),
                error => System.Diagnostics.Trace.TraceError(
                    "Workspace session-time stream failed: {0}", error));
        Refresh();
    }

    private void Refresh()
    {
        if (Volatile.Read(ref disposed) != 0)
            return;

        var display = session.Current.Clock.SimulationTime.ToString(@"hh\:mm\:ss");
        if (Display == display)
            return;

        Display = display;
        OnPropertyChanged(nameof(Display));
    }
}
