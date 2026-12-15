using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Progression;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Presentation.Services;
using NullByte.ViewModels.Workspace.Activities;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.IO;

namespace NullByte.ViewModels.Workspace;

public sealed partial class AugmentationsPageViewModel : ActivityPageViewModelBase
{
    private readonly IGameSaveCoordinator saveCoordinator;
    private readonly IUserDialogService dialogs;
    private ImmutableDictionary<string, double> lastFactionReputation =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);

    public AugmentationsPageViewModel(
        IGameSession session,
        IGameSaveCoordinator saveCoordinator,
        IUserDialogService dialogs) : base(session)
    {
        this.saveCoordinator = saveCoordinator ?? throw new ArgumentNullException(nameof(saveCoordinator));
        this.dialogs = dialogs ?? throw new ArgumentNullException(nameof(dialogs));
    }

    public event Action? InstallationCompleted;

    public ObservableCollection<AugmentationItemViewModel> Augmentations { get; } = [];
    public ObservableCollection<string> PurchaseQueue { get; } = [];
    public ObservableCollection<string> InstalledAugmentations { get; } = [];

    [ObservableProperty]
    public partial AugmentationItemViewModel? SelectedAugmentation { get; set; }

    [ObservableProperty]
    public partial int InstallCount { get; set; }

    public string QueueText => PurchaseQueue.Count == 0 ? "No augmentations queued" : string.Join(Environment.NewLine, PurchaseQueue);
    public string InstalledText => InstalledAugmentations.Count == 0 ? "No augmentations installed" : string.Join(Environment.NewLine, InstalledAugmentations);
    public bool CanInstallAugmentations
    {
        get
        {
            var capabilities = Session.Current.Current.AvailableCapabilityIds;
            return PurchaseQueue.Count > 0 &&
                   capabilities.Contains("prestige.install", StringComparer.Ordinal);
        }
    }

    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);

        // Reputation changes continuously and intentionally do not publish configuration-change
        // events. Refresh offers only when a seller's reputation crosses an offer's threshold.
        var reputationThresholdCrossed = Augmentations.Any(augmentation =>
        {
            var previous = lastFactionReputation.GetValueOrDefault(augmentation.SellerFactionId);
            var current = view.FactionReputation.GetValueOrDefault(augmentation.SellerFactionId);
            return augmentation.IsReputationRequirementCrossed(previous, current);
        });
        lastFactionReputation = view.FactionReputation.WithComparers(StringComparer.OrdinalIgnoreCase);

        if (reputationThresholdCrossed)
            _ = RefreshAsync();

        OnPropertyChanged(nameof(CanInstallAugmentations));
    }
    [ObservableProperty] public partial string InstallPreviewText { get; set; } = "No installation pending";
    [ObservableProperty] public partial string FavorPreviewText { get; set; } = "No faction favor will be gained";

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
            OnPropertyChanged(nameof(CanInstallAugmentations));
            var resultingLevels = view.Installed.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
            foreach (var augmentationId in view.Queue)
                resultingLevels[augmentationId] = resultingLevels.GetValueOrDefault(augmentationId) + 1;
            InstallPreviewText = resultingLevels.Count == 0
                ? "No augmentations will be installed"
                : string.Join(Environment.NewLine, resultingLevels.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                    .Select(item =>
                    {
                        var name = view.Offers.FirstOrDefault(offer => offer.Id.Equals(item.Key, StringComparison.OrdinalIgnoreCase))?.Name ?? item.Key;
                        return $"{name} ×{item.Value}";
                    }));
            var favorGains = view.FavorAfterInstallation
                .Where(item => item.Value > view.FavorBeforeInstallation.GetValueOrDefault(item.Key))
                .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                .Select(item => $"{item.Key}: {view.FavorBeforeInstallation.GetValueOrDefault(item.Key):N0} → {item.Value:N0}");
            FavorPreviewText = string.Join(Environment.NewLine, favorGains);
            if (string.IsNullOrEmpty(FavorPreviewText))
                FavorPreviewText = "No additional faction favor will be gained";
        });
    }

    [RelayCommand]
    private async Task InstallAugmentationsAsync()
    {
        if (!CanInstallAugmentations)
            return;

        var confirmed = await dialogs.ConfirmAsync(
            "Install augmentations",
            $"Install {PurchaseQueue.Count} queued augmentation(s)?\n\nResulting installed levels:\n{InstallPreviewText}\n\nFaction favor after conversion:\n{FavorPreviewText}\n\nThis starts a new run. Installed augmentations, faction favor, purchased programs and home-server files are retained; other run progress is reset.");
        if (!confirmed)
            return;

        try
        {
            await saveCoordinator.PrestigeAsync();
            Status = "Augmentations installed. A new run has started.";
            InstallationCompleted?.Invoke();
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or GameSaveRestoreException)
        {
            Status = exception.Message;
            await dialogs.ShowErrorAsync("Augmentation installation failed", exception.Message);
        }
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

    public bool IsReputationRequirementCrossed(double previousReputation, double currentReputation) =>
        previousReputation < ReputationRequired && currentReputation >= ReputationRequired;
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
