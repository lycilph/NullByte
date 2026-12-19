using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Events;
using NullByte.Core.GameRuntime.Views;
using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Shared lifecycle for workspace pages that follow the active game. While a page is active it observes the
/// session's stable <see cref="IGameSession.Views"/> stream (and optionally <see cref="IGameSession.Events"/>)
/// on the UI thread. The streams survive game replacement, so a page never resubscribes; it only gets
/// <see cref="OnGameBound"/> when it has to load or reset state that belongs to a specific game.
/// </summary>
public abstract partial class GamePageViewModelBase : ObservableObject, IDisposable
{
    private static readonly Actor UiActor = new(ActorKind.Ui, string.Empty);

    private IDisposable? subscription;
    private volatile bool isActive;
    private int refreshRunning;
    private int refreshRequested;
    private int disposed;

    protected GamePageViewModelBase(IGameSession session)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Dispatcher = Application.Current?.Dispatcher ?? System.Windows.Threading.Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }

    protected IGameSession Session { get; }
    protected Dispatcher Dispatcher { get; }

    /// <summary>True while the page is visible and not disposed.</summary>
    protected bool IsActive => isActive && Volatile.Read(ref disposed) == 0;

    protected bool IsDisposed => Volatile.Read(ref disposed) != 0;

    /// <summary>Set to true to receive <see cref="OnGameEvent"/>. Pages that ignore events skip the subscription.</summary>
    protected virtual bool ObservesEvents => false;

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
        OnActivating();

        var context = new DispatcherSynchronizationContext(Dispatcher);
        var name = GetType().Name;
        var views = Session.Views
            .ObserveOn(context)
            .Subscribe(OnViewChanged, error => System.Diagnostics.Trace.TraceError("{0} view stream failed: {1}", name, error));
        subscription = ObservesEvents
            ? new CompositeDisposable(
                views,
                Session.Events
                    .ObserveOn(context)
                    .Subscribe(OnGameEvent, error => System.Diagnostics.Trace.TraceError("{0} event stream failed: {1}", name, error)))
            : views;

        var game = Session.Current;
        OnViewChanged(game.Current);
        OnGameBound(game);
    }

    public void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        subscription?.Dispose();
        subscription = null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Session.Changed -= OnSessionChanged;
        isActive = false;
        subscription?.Dispose();
        subscription = null;
    }

    /// <summary>
    /// Called on the UI thread at the start of every activation, before the page subscribes. Reset per-visit
    /// state here; it is not called when the game is replaced while the page stays active.
    /// </summary>
    protected virtual void OnActivating()
    {
    }

    /// <summary>
    /// Called on the UI thread when the page becomes active and again when the game is replaced while the
    /// page is active. Load or reset everything that belongs to <paramref name="game"/> here.
    /// </summary>
    protected virtual void OnGameBound(IGame game)
    {
    }

    /// <summary>Called on the UI thread for every published view of the active game.</summary>
    protected virtual void OnViewChanged(GameDynamicView view) => PlayerMoney = view.PlayerMoney;

    /// <summary>Called on the UI thread for game events when <see cref="ObservesEvents"/> is true.</summary>
    protected virtual void OnGameEvent(GameEvent gameEvent)
    {
    }

    /// <summary>True while the page is active and <paramref name="game"/> is still the session's game.</summary>
    protected bool CanApply(IGame game) => IsActive && ReferenceEquals(game, Session.Current);

    /// <summary>Runs <paramref name="apply"/> on the UI thread unless the page was deactivated or the game was replaced.</summary>
    protected async Task ApplyAsync(IGame game, Action apply)
    {
        if (!CanApply(game)) return;
        await Dispatcher.InvokeAsync(() =>
        {
            if (CanApply(game)) apply();
        });
    }

    /// <summary>
    /// Submits <paramref name="command"/> as the UI actor to the active game. Returns null, after setting
    /// <see cref="Status"/>, when the game was replaced before the command completed or the game was disposed.
    /// </summary>
    protected async Task<CommandResult<TResult>?> SubmitUiAsync<TResult>(ICommand<TResult> command, string gameChangedMessage)
    {
        var game = Session.Current;
        try
        {
            var result = await game.SubmitAsync(command, UiActor);
            if (!ReferenceEquals(game, Session.Current))
            {
                Status = gameChangedMessage;
                return null;
            }

            return result;
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
            return null;
        }
    }

    /// <summary>
    /// Runs <paramref name="load"/> against the active game. Requests made while a load is running are
    /// coalesced into one more load afterwards, so a change published during a load is never missed.
    /// Loads stop when the page is deactivated or disposed. <paramref name="load"/> handles its own errors.
    /// </summary>
    protected async Task RunCoalescedAsync(Func<IGame, Task> load)
    {
        Volatile.Write(ref refreshRequested, 1);
        while (Volatile.Read(ref refreshRequested) == 1)
        {
            if (Interlocked.CompareExchange(ref refreshRunning, 1, 0) != 0) return;

            try
            {
                while (Interlocked.Exchange(ref refreshRequested, 0) == 1)
                {
                    if (!IsActive) break;
                    await load(Session.Current).ConfigureAwait(false);
                }
            }
            finally
            {
                Volatile.Write(ref refreshRunning, 0);
            }
        }
    }

    private void OnSessionChanged(IGame game)
    {
        if (!IsActive) return;
        if (Dispatcher.CheckAccess()) BindGame(game);
        else _ = Dispatcher.BeginInvoke(() => BindGame(game));
    }

    private void BindGame(IGame game)
    {
        if (CanApply(game)) OnGameBound(game);
    }
}
