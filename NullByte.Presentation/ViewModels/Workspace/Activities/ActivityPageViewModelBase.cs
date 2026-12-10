using System.Reactive.Disposables;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Shared lifecycle for the Work, Study, Training and Crime pages. While a page is visible it follows the
/// published game view and re-queries its configuration about once a second, because reputation, success
/// chances and skill thresholds change as the activity runs.
/// </summary>
public abstract partial class ActivityPageViewModelBase : ObservableObject, IDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private IDisposable? subscription;
    private volatile bool isActive;
    private int refreshing;
    private int disposed;

    protected ActivityPageViewModelBase(IGameSession session)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Dispatcher = Application.Current?.Dispatcher ?? System.Windows.Threading.Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }

    protected IGameSession Session { get; }
    protected Dispatcher Dispatcher { get; }

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
        Subscribe(Session.Current);
    }

    public void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        subscription?.Dispose();
        subscription = null;
    }

    public async Task RefreshAsync()
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (Interlocked.CompareExchange(ref refreshing, 1, 0) != 0) return;

        var game = Session.Current;
        try
        {
            await LoadAsync(game, Session.Queries).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not refresh the activity page: {0}", exception);
        }
        finally
        {
            Interlocked.Exchange(ref refreshing, 0);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Session.Changed -= OnSessionChanged;
        isActive = false;
        subscription?.Dispose();
        subscription = null;
    }

    /// <summary>Queries what the page needs and hands the result to <see cref="ApplyAsync"/>.</summary>
    protected abstract Task LoadAsync(IGame game, IGameQueries queries);

    protected virtual void OnViewChanged(GameDynamicView view) => PlayerMoney = view.PlayerMoney;

    /// <summary>Runs <paramref name="apply"/> on the UI thread unless the page was deactivated or the game was replaced.</summary>
    protected async Task ApplyAsync(IGame game, Action apply)
    {
        if (!CanApply(game)) return;
        await Dispatcher.InvokeAsync(() =>
        {
            if (CanApply(game)) apply();
        });
    }

    protected async Task SubmitAsync(ICommand<string> command, string fallbackMessage)
    {
        var game = Session.Current;
        try
        {
            var result = await game.SubmitAsync(command, new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, Session.Current))
            {
                Status = "The active game changed before the request completed.";
                return;
            }

            Status = result.IsSuccess ? result.Value! : result.Message ?? fallbackMessage;
            RequestRefresh();
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    private bool CanApply(IGame game) =>
        Volatile.Read(ref disposed) == 0 && isActive && ReferenceEquals(game, Session.Current);

    private void RequestRefresh() => _ = RefreshAsync();

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (Dispatcher.CheckAccess()) Subscribe(game);
        else _ = Dispatcher.BeginInvoke(() => Subscribe(game));
    }

    private void Subscribe(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive || !ReferenceEquals(game, Session.Current)) return;

        subscription?.Dispose();
        var context = new DispatcherSynchronizationContext(Dispatcher);
        subscription = new CompositeDisposable(
            game.Views
                .ObserveOn(context)
                .Subscribe(OnViewChanged, error => System.Diagnostics.Trace.TraceError("Activity view stream failed: {0}", error)),
            game.Views
                .Sample(RefreshInterval)
                .Subscribe(_ => RequestRefresh(), error => System.Diagnostics.Trace.TraceError("Activity refresh stream failed: {0}", error)));
        OnViewChanged(game.Current);
        RequestRefresh();
    }
}
