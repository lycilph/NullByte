using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Programs;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;

public sealed partial class DarkWebPageViewModel : EnhancedQueryPageViewModel
{
    private readonly List<ProgramListingViewModel> sortedRows = [];
    private readonly Dictionary<string, ProgramListingViewModel> rowsById = new(StringComparer.OrdinalIgnoreCase);
    private decimal money;
    private bool hasHostControls;
    private ProgramListingFilter activeFilter = ProgramListingFilter.All;

    public DarkWebPageViewModel(IGameSession session, IDispatcher dispatcher)
        : base(session, dispatcher)
    {
        Title = "Program broker";
        Filters =
        [
            new ProgramFilterOptionViewModel(ProgramListingFilter.All, "All offers"),
            new ProgramFilterOptionViewModel(ProgramListingFilter.Network, "Network"),
            new ProgramFilterOptionViewModel(ProgramListingFilter.PortOpeners, "Port openers"),
            new ProgramFilterOptionViewModel(ProgramListingFilter.Root, "Root"),
            new ProgramFilterOptionViewModel(ProgramListingFilter.Owned, "Owned")
        ];
    }

    public ObservableCollection<ProgramFilterOptionViewModel> Filters { get; }

    public ObservableCollection<ProgramListingViewModel> Offers { get; } = [];

    public ProgramListingFilter ActiveFilter => activeFilter;

    [ObservableProperty]
    public partial string WalletText { get; set; } = "$0.00";

    [ObservableProperty]
    public partial int OwnedCount { get; set; }

    [ObservableProperty]
    public partial int TotalCount { get; set; }

    [ObservableProperty]
    public partial string OwnedSummaryText { get; set; } = "0 of 0 programs owned";

    [ObservableProperty]
    public partial bool ShowEmptyState { get; set; } = true;

    [ObservableProperty]
    public partial string EmptyMessage { get; set; } = "No programs are available.";

    [ObservableProperty]
    public partial string EmptyHint { get; set; } = string.Empty;

    protected override async Task LoadCoreAsync(long expectedGeneration, IGame runtime)
    {
        var catalog = await Session.QueryAsync(new GetProgramCatalogQuery()).ConfigureAwait(false);
        PostLoad(expectedGeneration, runtime, () => ApplyCatalog(catalog));
    }

    protected override void ApplyView(GameView view)
    {
        money = view.Player.Money;
        hasHostControls = view.Unlocks.Unlocked.Contains(UnlockIds.HostControls, StringComparer.Ordinal);
        WalletText = ProgramListingAdvisor.FormatMoneyExact(money);
        RefreshRowStates();
        UpdateContextStatus();
    }

    private void ApplyCatalog(ProgramCatalogQueryResult catalog)
    {
        IEnumerable<ProgramOfferQueryResult> offers = catalog.Offers.IsDefault ? [] : catalog.Offers;
        var sortedOffers = offers
            .OrderBy(offer => offer.Price)
            .ThenBy(offer => offer.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(offer => offer.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var nextSorted = new List<ProgramListingViewModel>(sortedOffers.Count);
        var nextById = new Dictionary<string, ProgramListingViewModel>(StringComparer.OrdinalIgnoreCase);
        foreach (var offer in sortedOffers)
        {
            if (!rowsById.TryGetValue(offer.Id, out var row))
                row = new ProgramListingViewModel(offer, money, hasHostControls, IsBusy);
            else
                row.UpdateCatalog(offer, money, hasHostControls, IsBusy);

            nextSorted.Add(row);
            nextById[offer.Id] = row;
        }

        sortedRows.Clear();
        sortedRows.AddRange(nextSorted);
        rowsById.Clear();
        foreach (var pair in nextById)
            rowsById[pair.Key] = pair.Value;

        RefreshSummary();
        ReconcileVisibleRows();
    }

    protected override void OnRuntimeReplaced()
    {
        money = 0m;
        hasHostControls = false;
        activeFilter = ProgramListingFilter.All;
        sortedRows.Clear();
        rowsById.Clear();
        Offers.Clear();
        TotalCount = 0;
        OwnedCount = 0;
        OwnedSummaryText = "0 of 0 programs owned";
        WalletText = ProgramListingAdvisor.FormatMoneyExact(0m);
        SetPageStatus(string.Empty);
        SetContextStatus("No programs are available.");
        UpdateFilterOptions();
        ShowEmptyState = true;
        EmptyMessage = ProgramListingAdvisor.EmptyMessage(activeFilter);
        EmptyHint = ProgramListingAdvisor.EmptyHint(activeFilter);
    }

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is ProgramPurchased or UnlockGranted)
            RequestReload();
    }

    protected override void OnBusyStateChanged(bool value) => RefreshRowStates();

    [RelayCommand]
    private void SelectFilter(ProgramFilterOptionViewModel? option)
    {
        if (option is null || option.Filter == activeFilter)
            return;

        activeFilter = option.Filter;
        UpdateFilterOptions();
        ReconcileVisibleRows();
    }

    [RelayCommand]
    private async Task BuyAsync(ProgramListingViewModel? listing)
    {
        if (listing is null || !listing.CanBuy || IsBusy)
            return;

        await StartAsync(
            new PurchaseProgramCommand(listing.Id),
            result => $"{result.Name} acquired for {ProgramListingAdvisor.FormatMoney(result.Price)}.",
            "Unable to purchase that program.");
    }

    private void RefreshRowStates()
    {
        foreach (var row in sortedRows)
            row.UpdateState(money, hasHostControls, IsBusy);
    }

    private void RefreshSummary()
    {
        TotalCount = sortedRows.Count;
        OwnedCount = sortedRows.Count(row => row.IsOwned);
        OwnedSummaryText = $"{OwnedCount} of {TotalCount} programs owned";
        WalletText = ProgramListingAdvisor.FormatMoneyExact(money);
        UpdateFilterOptions();
        UpdateContextStatus();
    }

    private void UpdateFilterOptions()
    {
        foreach (var option in Filters)
        {
            var count = option.Filter switch
            {
                ProgramListingFilter.All => sortedRows.Count,
                ProgramListingFilter.Network => sortedRows.Count(row => row.Category == ProgramCategory.Network),
                ProgramListingFilter.PortOpeners => sortedRows.Count(row => row.Category == ProgramCategory.PortOpener),
                ProgramListingFilter.Root => sortedRows.Count(row => row.Category == ProgramCategory.Root),
                ProgramListingFilter.Owned => sortedRows.Count(row => row.IsOwned),
                _ => 0
            };
            option.Update(count, option.Filter == activeFilter);
        }
    }

    private void ReconcileVisibleRows()
    {
        var desired = sortedRows
            .Where(row => ProgramListingAdvisor.MatchesFilter(row.Category, row.IsOwned, activeFilter))
            .ToList();
        var desiredSet = desired.ToHashSet();

        for (var index = Offers.Count - 1; index >= 0; index--)
        {
            if (!desiredSet.Contains(Offers[index]))
                Offers.RemoveAt(index);
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var row = desired[index];
            var currentIndex = Offers.IndexOf(row);
            if (currentIndex < 0)
                Offers.Insert(index, row);
            else if (currentIndex != index)
                Offers.Move(currentIndex, index);
        }

        ShowEmptyState = Offers.Count == 0;
        EmptyMessage = ProgramListingAdvisor.EmptyMessage(activeFilter);
        EmptyHint = ProgramListingAdvisor.EmptyHint(activeFilter);
    }

    private void UpdateContextStatus()
    {
        var status = TotalCount == 0
            ? "No programs are available."
            : !hasHostControls
                ? "Purchasing locked: requires host controls (host.controls)."
                : $"{OwnedCount} of {TotalCount} programs owned. Balance {ProgramListingAdvisor.FormatMoneyExact(money)}.";
        SetContextStatus(status);
    }
}
