using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace;

/// <summary>
/// Presentation model for the Dark Web page. Follows the published game view while
/// visible (see <see cref="GamePageViewModelBase.Activate"/>); no queries run until the page is shown.
/// </summary>
public partial class DarkWebPageViewModel : GamePageViewModelBase
{
    public DarkWebPageViewModel(IGameSession session) : base(session)
    {
        Status = "Secure connection established.";
    }

    public ObservableCollection<ProgramOfferViewModel> Programs { get; } = [];
    public event Action? ProgramsChanged;

    protected override void OnGameBound(IGame game) => _ = LoadCatalogAsync();

    [RelayCommand]
    private Task RefreshAsync() => LoadCatalogAsync();

    /// <summary>
    /// Loads the program catalog. Requests made while a load is running are coalesced
    /// into one more load afterwards, so a change published during a load is not missed.
    /// </summary>
    private Task LoadCatalogAsync() => RunCoalescedAsync(async game =>
    {
        try
        {
            var offers = await Session.Queries.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
            await ApplyAsync(game, () =>
            {
                Programs.Clear();
                var programViewModels = offers.Select(offer => new ProgramOfferViewModel(offer.Id, offer.Name, offer.Description, offer.Price, offer.IsOwned, PurchaseAsync));
                foreach (var offer in ProgramOfferViewModel.SortByPrice(programViewModels)) Programs.Add(offer);
                PlayerMoney = game.Current.PlayerMoney;
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            await ApplyAsync(game, () => Status = exception.Message);
        }
    });

    private async Task PurchaseAsync(string id)
    {
        var result = await SubmitUiAsync(
            new PurchaseProgramCommand(id),
            "The active game changed before the purchase completed.");
        if (result is null) return;

        Status = result.IsSuccess
            ? $"{result.Value!.ProgramName} purchased for $" + result.Value.Price.ToString("N0") + "."
            : result.Message ?? "Purchase rejected.";
        if (result.IsSuccess)
        {
            await LoadCatalogAsync();
            ProgramsChanged?.Invoke();
        }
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
