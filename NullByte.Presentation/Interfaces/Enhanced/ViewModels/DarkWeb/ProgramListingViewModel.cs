using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.Gameplay.Programs;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;

public sealed partial class ProgramListingViewModel : ObservableObject
{
    public ProgramListingViewModel(
        ProgramOfferQueryResult offer,
        decimal money,
        bool hasHostControls,
        bool isBusy)
    {
        ArgumentNullException.ThrowIfNull(offer);
        Id = offer.Id;
        UpdateCatalog(offer, money, hasHostControls, isBusy);
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Description { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Tagline { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ProgramCategory Category { get; set; }

    [ObservableProperty]
    public partial string CategoryLabel { get; set; } = string.Empty;

    [ObservableProperty]
    public partial decimal Price { get; set; }

    [ObservableProperty]
    public partial string PriceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsOwned { get; set; }

    [ObservableProperty]
    public partial bool CanBuy { get; set; }

    [ObservableProperty]
    public partial bool IsUnaffordable { get; set; }

    [ObservableProperty]
    public partial string ButtonText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ButtonHelpText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ButtonAutomationName { get; set; } = string.Empty;

    public string RowAutomationName => $"{Name}, {CategoryLabel}, {Tagline}, {PriceText}, {ButtonText}";

    public void UpdateCatalog(
        ProgramOfferQueryResult offer,
        decimal money,
        bool hasHostControls,
        bool isBusy)
    {
        ArgumentNullException.ThrowIfNull(offer);

        var previousAutomation = RowAutomationName;
        Name = offer.Name;
        Description = offer.Description;
        Tagline = offer.Tagline;
        Category = offer.Category;
        CategoryLabel = ProgramListingAdvisor.CategoryLabel(offer.Category);
        Price = offer.Price;
        PriceText = ProgramListingAdvisor.FormatMoney(offer.Price);
        IsOwned = offer.IsOwned;
        UpdateState(money, hasHostControls, isBusy);
        if (!string.Equals(previousAutomation, RowAutomationName, StringComparison.Ordinal))
            OnPropertyChanged(nameof(RowAutomationName));
    }

    public void UpdateState(decimal money, bool hasHostControls, bool isBusy)
    {
        var previousAutomation = RowAutomationName;
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            Name,
            Price,
            IsOwned,
            hasHostControls,
            money,
            isBusy);
        CanBuy = presentation.CanBuy;
        IsUnaffordable = presentation.IsUnaffordable;
        ButtonText = presentation.ButtonText;
        ButtonHelpText = presentation.ButtonHelpText;
        ButtonAutomationName = presentation.ButtonAutomationName;
        if (!string.Equals(previousAutomation, RowAutomationName, StringComparison.Ordinal))
            OnPropertyChanged(nameof(RowAutomationName));
    }
}
