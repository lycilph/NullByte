using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.ViewModels.Workspace;

public partial class DarkWebViewModel : ObservableObject
{
    private readonly IGameSession session;
    public DarkWebViewModel(IGameSession session) { this.session = session ?? throw new ArgumentNullException(nameof(session)); _ = RefreshAsync(); }
    public ObservableCollection<ProgramOfferViewModel> Programs { get; } = [];
    [ObservableProperty] public partial string Status { get; set; } = "Secure connection established.";
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }
    public event Action? ProgramsChanged;

    [RelayCommand]
    private async Task RefreshAsync()
    {
        var game = session.Current;
        if (game is not IGameQueries queries) return;
        try
        {
            var offers = await queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            if (!ReferenceEquals(game, session.Current)) return;
            await (System.Windows.Application.Current?.Dispatcher ?? System.Windows.Threading.Dispatcher.CurrentDispatcher).InvokeAsync(() =>
            {
                Programs.Clear();
                var programViewModels = offers.Select(offer => new ProgramOfferViewModel(offer.Id, offer.Name, offer.Description, offer.Price, offer.IsOwned, PurchaseAsync));
                foreach (var offer in ProgramOfferViewModel.SortByPrice(programViewModels)) Programs.Add(offer);
                PlayerMoney = game.Current.PlayerMoney;
            });
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException) { Status = exception.Message; }
    }

    private async Task PurchaseAsync(string id)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(new PurchaseProgramCommand(id), new NullByte.Core.GameRuntime.Commands.Actor(NullByte.Core.GameRuntime.Commands.ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current)) return;
            Status = result.IsSuccess ? $"{result.Value!.ProgramName} purchased for $" + result.Value.Price.ToString("N0") + "." : result.Message ?? "Purchase rejected.";
            if (result.IsSuccess) { await RefreshAsync(); ProgramsChanged?.Invoke(); }
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException) { Status = exception.Message; }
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
