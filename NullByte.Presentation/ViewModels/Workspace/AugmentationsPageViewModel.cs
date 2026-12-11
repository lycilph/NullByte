using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace;

public sealed partial class AugmentationsPageViewModel : ActivityPageViewModelBase
{
    public AugmentationsPageViewModel(IGameSession session) : base(session) { }

    public ObservableCollection<AugmentationItemViewModel> Augmentations { get; } = [];
    public ObservableCollection<string> PurchaseQueue { get; } = [];
    public ObservableCollection<string> InstalledAugmentations { get; } = [];

    [ObservableProperty]
    public partial AugmentationItemViewModel? SelectedAugmentation { get; set; }

    [ObservableProperty]
    public partial int InstallCount { get; set; }

    public string QueueText => PurchaseQueue.Count == 0 ? "No augmentations queued" : string.Join(Environment.NewLine, PurchaseQueue);
    public string InstalledText => InstalledAugmentations.Count == 0 ? "No augmentations installed" : string.Join(Environment.NewLine, InstalledAugmentations);

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        var view = await queries.QueryAsync(new GetAugmentationStateQuery()).ConfigureAwait(false);
        await ApplyAsync(game, () =>
        {
            var selectedId = SelectedAugmentation?.Id;
            Augmentations.Clear();
            foreach (var offer in view.Offers)
                Augmentations.Add(new AugmentationItemViewModel(offer));
            SelectedAugmentation = Augmentations.FirstOrDefault(item =>
                item.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase))
                ?? Augmentations.FirstOrDefault();

            PurchaseQueue.Clear();
            foreach (var id in view.Queue)
                PurchaseQueue.Add(view.Offers.FirstOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name ?? id);
            InstalledAugmentations.Clear();
            foreach (var (id, level) in view.Installed.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase))
            {
                var name = view.Offers.FirstOrDefault(item => item.Id.Equals(id, StringComparison.OrdinalIgnoreCase))?.Name ?? id;
                InstalledAugmentations.Add(level > 1 ? $"{name} ×{level}" : name);
            }
            InstallCount = view.InstallCount;
            OnPropertyChanged(nameof(QueueText));
            OnPropertyChanged(nameof(InstalledText));
        });
    }

    [RelayCommand]
    private async Task PurchaseSelectedAugmentationAsync()
    {
        if (SelectedAugmentation is not { CanPurchase: true } augmentation)
            return;

        await SubmitAsync(
            new PurchaseAugmentationCommand(augmentation.Id),
            "Could not purchase the augmentation.");
        await RefreshAsync();
    }
}

public sealed class AugmentationItemViewModel : ObservableObject
{
    public AugmentationItemViewModel(AugmentationOfferView offer)
    {
        ArgumentNullException.ThrowIfNull(offer);
        Id = offer.Id;
        Name = offer.Name;
        Description = offer.Description;
        SellerFactionId = offer.SellerFactionId;
        Price = offer.Price;
        ReputationRequired = offer.ReputationRequired;
        Repeatable = offer.Repeatable;
        Availability = offer.Availability;
        PrerequisitesText = offer.Prerequisites.Count == 0 ? "None" : string.Join(", ", offer.Prerequisites);
        EffectsText = string.Join(Environment.NewLine, offer.Effects.OrderBy(item => item.Key, StringComparer.Ordinal)
            .Select(item => $"{item.Key}: ×{item.Value:N2}"));
        InstalledLevel = offer.InstalledLevel;
        QueuedCount = offer.QueuedCount;
    }

    public string Id { get; }
    public string Name { get; }
    public string Description { get; }
    public string SellerFactionId { get; }
    public string SellerText => string.IsNullOrWhiteSpace(SellerFactionId) ? "Any faction" : SellerFactionId;
    public decimal Price { get; }
    public string PriceText => $"${Price:N0}";
    public double ReputationRequired { get; }
    public bool Repeatable { get; }
    public AugmentationAvailability Availability { get; }
    public string PrerequisitesText { get; }
    public string EffectsText { get; }
    public int InstalledLevel { get; }
    public int QueuedCount { get; }
    public bool CanPurchase => Availability == AugmentationAvailability.Available;
    public string AvailabilityText => Availability switch
    {
        AugmentationAvailability.Available => "Available",
        AugmentationAvailability.AlreadyOwned => "Already owned",
        AugmentationAvailability.NeedsFactionMembership => "Join a selling faction",
        AugmentationAvailability.MissingPrerequisites => "Missing prerequisites",
        AugmentationAvailability.NeedsReputation => "Insufficient faction reputation",
        AugmentationAvailability.NeedsMoney => "Insufficient funds",
        _ => Availability.ToString()
    };
}
