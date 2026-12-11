using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation model for the Dark Web page. Follows the published game view while
/// visible (see <see cref="Activate"/>); no queries run until the page is shown.
/// </summary>
public partial class DarkWebViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private IGame? subscribedGame;
    private volatile bool isActive;
    private int refreshRunning;
    private int refreshRequested;
    private int disposed;

    public DarkWebViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    public ObservableCollection<ProgramOfferViewModel> Programs { get; } = [];
    [ObservableProperty] public partial string Status { get; set; } = "Secure connection established.";
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }
    public event Action? ProgramsChanged;

    public void Activate()
    {
        if (Volatile.Read(ref disposed) != 0 || isActive) return;
        isActive = true;
        SubscribeToGame(session.Current);
    }

    public void Deactivate()
    {
        if (!isActive) return;
        isActive = false;
        gameSubscription?.Dispose();
        gameSubscription = null;
        subscribedGame = null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        isActive = false;
        gameSubscription?.Dispose();
        gameSubscription = null;
        subscribedGame = null;
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadCatalogAsync();

    /// <summary>
    /// Loads the program catalog. Requests made while a load is running are coalesced
    /// into one more load afterwards, so a change published during a load is not missed.
    /// </summary>
    private async Task LoadCatalogAsync()
    {
        Volatile.Write(ref refreshRequested, 1);
        while (Volatile.Read(ref refreshRequested) == 1)
        {
            if (Interlocked.CompareExchange(ref refreshRunning, 1, 0) != 0) return;

            try
            {
                while (Interlocked.Exchange(ref refreshRequested, 0) == 1)
                {
                    if (Volatile.Read(ref disposed) != 0 || !isActive) break;

                    var game = session.Current;
                    if (game is not IGameQueries queries) break;

                    try
                    {
                        var offers = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
                        await dispatcher.InvokeAsync(() =>
                        {
                            if (!CanApply(game)) return;
                            Programs.Clear();
                            var programViewModels = offers.Select(offer => new ProgramOfferViewModel(offer.Id, offer.Name, offer.Description, offer.Price, offer.IsOwned, PurchaseAsync));
                            foreach (var offer in ProgramOfferViewModel.SortByPrice(programViewModels)) Programs.Add(offer);
                            PlayerMoney = game.Current.PlayerMoney;
                        });
                    }
                    catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
                    {
                        await dispatcher.InvokeAsync(() =>
                        {
                            if (CanApply(game)) Status = exception.Message;
                        });
                    }
                }
            }
            finally
            {
                Volatile.Write(ref refreshRunning, 0);
            }
        }
    }

    private async Task PurchaseAsync(string id)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(new PurchaseProgramCommand(id), new Actor(ActorKind.Ui, string.Empty));
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current)) return;
            Status = result.IsSuccess ? $"{result.Value!.ProgramName} purchased for $" + result.Value.Price.ToString("N0") + "." : result.Message ?? "Purchase rejected.";
            if (result.IsSuccess) { await LoadCatalogAsync(); ProgramsChanged?.Invoke(); }
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            if (Volatile.Read(ref disposed) == 0 && ReferenceEquals(game, session.Current)) Status = exception.Message;
        }
    }

    private bool CanApply(IGame game) =>
        Volatile.Read(ref disposed) == 0 && isActive && ReferenceEquals(game, session.Current);

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (dispatcher.CheckAccess()) SubscribeToGame(game);
        else _ = dispatcher.BeginInvoke(() =>
        {
            if (ReferenceEquals(session.Current, game)) SubscribeToGame(game);
        });
    }

    private void SubscribeToGame(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive || !ReferenceEquals(game, session.Current)) return;
        if (ReferenceEquals(subscribedGame, game) && gameSubscription is not null) return;

        gameSubscription?.Dispose();
        subscribedGame = game;
        var context = new DispatcherSynchronizationContext(dispatcher);
        gameSubscription = game.Views
            .ObserveOn(context)
            .Subscribe(OnViewChanged, error => System.Diagnostics.Trace.TraceError("Dark Web view stream failed: {0}", error));
        PlayerMoney = game.Current.PlayerMoney;
        _ = LoadCatalogAsync();
    }

    private void OnViewChanged(GameDynamicView view)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        PlayerMoney = view.PlayerMoney;
    }
}

public sealed partial class ProgramOfferViewModel : ObservableObject
{
    private readonly Func<string, Task> purchase;
    public ProgramOfferViewModel(string id, string name, string description, decimal price, bool isOwned, Func<string, Task> purchase)
    { Id = id; Name = name; Description = description; Price = price; IsOwned = isOwned; this.purchase = purchase; }
    internal static IOrderedEnumerable<ProgramOfferViewModel> SortByPrice(IEnumerable<ProgramOfferViewModel> programs) =>
        programs.OrderBy(program => program.Price).ThenBy(program => program.Name, StringComparer.OrdinalIgnoreCase);

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public decimal Price { get; }
    [ObservableProperty] public partial bool IsOwned { get; set; }
    public bool CanPurchase => !IsOwned;
    partial void OnIsOwnedChanged(bool value) => OnPropertyChanged(nameof(CanPurchase));
    [RelayCommand] private Task PurchaseAsync() => purchase(Id);
}
