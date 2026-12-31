using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.Scripting;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;

public sealed partial class AugmentationsPageViewModel : EnhancedQueryPageViewModel
{
    private readonly IScriptSuspender scriptSuspender;
    private readonly Func<string?, Task<bool>>? joinFaction;
    private readonly Dictionary<string, FactionStandingQueryResult> factionsById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AugmentationOfferQueryResult> offersById = new(StringComparer.OrdinalIgnoreCase);
    private ImmutableArray<string> unlocked = [];
    private decimal money;
    private string? pendingSellerId;
    private bool hasCatalog;

    public AugmentationsPageViewModel(
        IGameSession session,
        IDispatcher dispatcher,
        IScriptSuspender? scriptSuspender = null,
        Func<string?, Task<bool>>? joinFaction = null)
        : base(session, dispatcher)
    {
        this.scriptSuspender = scriptSuspender ?? new NullScriptSuspender();
        this.joinFaction = joinFaction;
        Title = "Backchannel broker";
    }

    public ObservableCollection<SellerGroupViewModel> JoinedGroups { get; } = [];

    public ObservableCollection<SellerGroupViewModel> OtherGroups { get; } = [];

    public ObservableCollection<OfferViewModel> Offers { get; } = [];

    public ObservableCollection<InstalledAugmentationViewModel> Installed { get; } = [];

    public ObservableCollection<string> QueuedItems { get; } = [];

    public ObservableCollection<InstallLevelViewModel> InstallLevels { get; } = [];

    public ObservableCollection<FavorPreviewRowViewModel> FavorPreview { get; } = [];

    [ObservableProperty]
    public partial SellerGroupViewModel? AnyFactionGroup { get; set; }

    [ObservableProperty]
    public partial SellerGroupViewModel? SelectedGroup { get; set; }

    [ObservableProperty]
    public partial string SummaryText { get; set; } = "0 queued · 0 installed · 0 installations";

    [ObservableProperty]
    public partial int QueuedCount { get; set; }

    [ObservableProperty]
    public partial int InstalledCount { get; set; }

    [ObservableProperty]
    public partial int InstallCount { get; set; }

    [ObservableProperty]
    public partial bool HasQueued { get; set; }

    [ObservableProperty]
    public partial bool IsInstallConfirming { get; set; }

    public bool HasOtherContacts => OtherGroups.Count > 0;

    public bool HasAnyFactionGroup => AnyFactionGroup is not null;

    public string PriceWarningText => "Prices rise with each queued augmentation.";

    public string InstallWarningText => "This starts a new run";

    public bool CanInstall =>
        HasQueued &&
        HasPrestigeUnlock &&
        !IsBusy &&
        !IsInstallConfirming;

    public bool CanConfirmInstall =>
        IsInstallConfirming &&
        HasQueued &&
        HasPrestigeUnlock &&
        !IsBusy;

    public string InstallDisabledReason
    {
        get
        {
            if (IsInstallConfirming)
                return string.Empty;
            if (!HasQueued)
                return "No augmentations are queued.";
            if (!HasPrestigeUnlock)
                return "Requires Install augmentations (prestige.install).";
            if (IsBusy)
                return "Busy.";
            return string.Empty;
        }
    }

    public bool HasInstallDisabledReason => InstallDisabledReason.Length > 0;

    private bool HasPrestigeUnlock => unlocked.Contains(UnlockIds.PrestigeInstall, StringComparer.Ordinal);

    private bool HasPurchaseUnlock => unlocked.Contains(UnlockIds.AugmentationsPurchase, StringComparer.Ordinal);

    private bool HasFactionsInspect => unlocked.Contains(UnlockIds.FactionsInspect, StringComparer.Ordinal);

    public void SelectSellerOnActivation(string? factionId)
    {
        pendingSellerId = string.IsNullOrWhiteSpace(factionId) ? null : factionId.Trim();
        if (pendingSellerId is not null && hasCatalog)
        {
            var match = FindSellerGroup(pendingSellerId);
            if (match is not null)
            {
                SelectedGroup = match;
                ApplyGroupSelection();
                pendingSellerId = null;
            }
        }
    }

    protected override void OnActivated()
    {
        IsInstallConfirming = false;
        RefreshInstallState();
    }

    protected override void OnRuntimeReplaced()
    {
        factionsById.Clear();
        offersById.Clear();
        unlocked = [];
        money = 0m;
        pendingSellerId = null;
        hasCatalog = false;
        JoinedGroups.Clear();
        OtherGroups.Clear();
        AnyFactionGroup = null;
        SelectedGroup = null;
        Offers.Clear();
        Installed.Clear();
        QueuedItems.Clear();
        InstallLevels.Clear();
        FavorPreview.Clear();
        IsInstallConfirming = false;
        QueuedCount = 0;
        InstalledCount = 0;
        InstallCount = 0;
        HasQueued = false;
        SummaryText = "0 queued · 0 installed · 0 installations";
        SetContextStatus(SummaryText);
        NotifyInstallState();
        OnPropertyChanged(nameof(HasOtherContacts));
        OnPropertyChanged(nameof(HasAnyFactionGroup));
    }

    protected override void ClearPendingSelection() => pendingSellerId = null;

    protected override void OnBusyStateChanged(bool value)
    {
        RefreshAllOfferStates();
        RefreshInstallState();
    }

    protected override async Task LoadCoreAsync(long expectedGeneration, IGame runtime)
    {
        var catalog = await Session.QueryAsync(new GetAugmentationCatalogQuery()).ConfigureAwait(false);
        var factions = await Session.QueryAsync(new GetFactionsQuery()).ConfigureAwait(false);
        PostLoad(expectedGeneration, runtime, () => ApplyCatalog(catalog, factions));
    }

    protected override void ApplyView(GameView view)
    {
        money = view.Player.Money;
        unlocked = view.Unlocks.Unlocked;
        RefreshAllOfferStates();
        RefreshInstallState();
    }

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is AugmentationPurchased
            or AugmentationInstalled
            or FactionInvited
            or FactionJoined)
        {
            RequestReload();
        }
    }

    [RelayCommand]
    private void SelectGroup(SellerGroupViewModel? group)
    {
        if (group is not null)
            SelectedGroup = group;
    }

    [RelayCommand]
    private async Task BuyAsync(OfferViewModel? offer)
    {
        if (offer is null || !offer.CanBuy || IsBusy || !IsActive)
            return;
        if (offer.Section is not (SellerGroupSection.Joined or SellerGroupSection.Any))
            return;

        string? sellerId = offer.Section == SellerGroupSection.Any ? null : offer.GroupSellerId;
        await StartAsync(
            new PurchaseAugmentationCommand(offer.Id, sellerId),
            failureFallback: "Unable to purchase the augmentation.");
    }

    [RelayCommand]
    private async Task JoinFactionAsync(OfferViewModel? offer)
    {
        if (offer is null || !offer.CanLink || joinFaction is null || IsBusy)
            return;

        if (!await joinFaction(offer.JoinTarget))
            SetPageStatus("The Factions page is unavailable.");
    }

    [RelayCommand]
    private void StartInstall()
    {
        if (!CanInstall)
            return;
        IsInstallConfirming = true;
        RefreshInstallState();
    }

    [RelayCommand]
    private void CancelInstall()
    {
        IsInstallConfirming = false;
        RefreshInstallState();
    }

    [RelayCommand]
    private async Task ConfirmInstallAsync()
    {
        if (!CanConfirmInstall)
            return;

        var runtime = Session.Active;
        var expectedGeneration = Generation;
        IsBusy = true;
        SetPageStatus(string.Empty);
        RefreshInstallState();

        CommandResult<AugmentationInstallResult> result;
        try
        {
            var fresh = await Session.QueryAsync(new GetAugmentationCatalogQuery()).ConfigureAwait(false);
            if (!IsActive ||
                expectedGeneration != Generation ||
                !ReferenceEquals(runtime, Session.Active) ||
                fresh.Queued.IsDefaultOrEmpty ||
                !HasPrestigeUnlock)
            {
                Dispatcher.Post(() => CompleteInstallPrecheckFailure(
                    runtime,
                    expectedGeneration,
                    fresh.Queued.IsDefaultOrEmpty
                        ? "No augmentations are queued for installation."
                        : "This action requires the 'prestige.install' capability, which is not available yet."));
                return;
            }

            await scriptSuspender.SuspendAsync().ConfigureAwait(false);
            result = await Session.SendAsync(new InstallAugmentationsCommand(), Actor.Ui).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Dispatcher.Post(() =>
            {
                if (!IsActive || expectedGeneration != Generation || !ReferenceEquals(runtime, Session.Active))
                    return;
                IsBusy = false;
                SetPageStatus(exception.Message);
                RefreshAllOfferStates();
                RefreshInstallState();
            });
            return;
        }

        Dispatcher.Post(() =>
        {
            if (!IsActive || expectedGeneration != Generation || !ReferenceEquals(runtime, Session.Active))
                return;
            IsBusy = false;
            IsInstallConfirming = false;
            SetPageStatus(result.IsSuccess ? string.Empty : result.Message ?? "Unable to install augmentations.");
            RefreshAllOfferStates();
            RefreshInstallState();
            RequestReload();
        });
    }

    private void CompleteInstallPrecheckFailure(IGame runtime, long expectedGeneration, string message)
    {
        if (!IsActive || expectedGeneration != Generation || !ReferenceEquals(runtime, Session.Active))
            return;
        IsBusy = false;
        SetPageStatus(message);
        RefreshAllOfferStates();
        RefreshInstallState();
    }

    private void ApplyCatalog(AugmentationCatalogQueryResult catalog, FactionsQueryResult factions)
    {
        factionsById.Clear();
        foreach (var faction in factions.Factions)
            factionsById[faction.Id] = faction;
        offersById.Clear();
        foreach (var offer in catalog.Offers)
            offersById[offer.Id] = offer;
        hasCatalog = true;

        var joinedIds = factions.Factions
            .Where(faction => faction.IsJoined)
            .Select(faction => faction.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var offers = catalog.Offers.IsDefault ? [] : catalog.Offers;
        var nonRepeatable = offers.Where(offer => !offer.Repeatable).ToList();
        var repeatable = offers.Where(offer => offer.Repeatable).ToList();

        var desiredJoined = new List<SellerGroupViewModel>();
        foreach (var faction in factions.Factions
                     .Where(faction => faction.IsJoined)
                     .OrderBy(faction => faction.Name, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase))
        {
            var sold = nonRepeatable
                .Where(offer => offer.SellerFactionIds.Any(id =>
                    string.Equals(id, faction.Id, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            if (sold.Count == 0)
                continue;
            desiredJoined.Add(new SellerGroupViewModel(
                $"joined:{faction.Id}",
                faction.Name,
                SellerGroupSection.Joined,
                faction.Id,
                ReputationText(faction.Reputation),
                sold.Count,
                sold.Select(offer => BuildOffer(offer, SellerGroupSection.Joined, faction.Id, faction.Name)).ToList()));
        }

        SellerGroupViewModel? desiredAny = null;
        if (repeatable.Count > 0)
        {
            desiredAny = new SellerGroupViewModel(
                "any",
                "Any faction",
                SellerGroupSection.Any,
                null,
                string.Empty,
                repeatable.Count,
                repeatable.Select(offer => BuildOffer(offer, SellerGroupSection.Any, null, null)).ToList());
        }

        var desiredOther = new List<SellerGroupViewModel>();
        foreach (var faction in factions.Factions
                     .Where(faction => !faction.IsJoined)
                     .OrderBy(faction => faction.Name, StringComparer.OrdinalIgnoreCase)
                     .ThenBy(faction => faction.Id, StringComparer.OrdinalIgnoreCase))
        {
            var sold = nonRepeatable
                .Where(offer =>
                    offer.SellerFactionIds.Any(id => string.Equals(id, faction.Id, StringComparison.OrdinalIgnoreCase)) &&
                    !offer.SellerFactionIds.Any(id => joinedIds.Contains(id)))
                .ToList();
            if (sold.Count == 0)
                continue;
            desiredOther.Add(new SellerGroupViewModel(
                $"other:{faction.Id}",
                faction.Name,
                SellerGroupSection.Other,
                faction.Id,
                ReputationText(faction.Reputation),
                sold.Count,
                sold.Select(offer => BuildOffer(offer, SellerGroupSection.Other, faction.Id, faction.Name)).ToList()));
        }

        ReconcileGroups(JoinedGroups, desiredJoined);
        ReconcileAnyGroup(desiredAny);
        ReconcileGroups(OtherGroups, desiredOther);
        OnPropertyChanged(nameof(HasOtherContacts));
        OnPropertyChanged(nameof(HasAnyFactionGroup));

        var previousKey = SelectedGroup?.Key;
        var pendingSeller = pendingSellerId;
        pendingSellerId = null;
        SellerGroupViewModel? selection = null;
        if (!string.IsNullOrWhiteSpace(pendingSeller))
        {
            selection = JoinedGroups.Concat(OtherGroups).FirstOrDefault(group =>
                string.Equals(group.SellerId, pendingSeller, StringComparison.OrdinalIgnoreCase));
        }
        selection ??= AllGroups().FirstOrDefault(group => group.Key == previousKey);
        selection ??= JoinedGroups.FirstOrDefault() ?? AnyFactionGroup ?? OtherGroups.FirstOrDefault();
        SelectedGroup = selection;
        ApplyGroupSelection();

        RebuildInstalled(catalog);
        RebuildEscrow(catalog);
        RebuildInstallPreview(catalog);
        RefreshAllOfferStates();
        RefreshInstallState();
    }

    private OfferViewModel BuildOffer(
        AugmentationOfferQueryResult offer,
        SellerGroupSection section,
        string? groupSellerId,
        string? groupSellerName)
    {
        var resolvedName = factionsById.TryGetValue(offer.SellerFactionId, out var resolved)
            ? resolved.Name
            : offer.SellerFactionId;
        return new OfferViewModel(offer, section, groupSellerId, groupSellerName, resolvedName);
    }

    private static void ReconcileGroups(
        ObservableCollection<SellerGroupViewModel> target,
        List<SellerGroupViewModel> desired)
    {
        var existing = target.ToDictionary(group => group.Key, StringComparer.OrdinalIgnoreCase);
        var desiredKeys = desired.Select(group => group.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = target.Count - 1; index >= 0; index--)
        {
            if (!desiredKeys.Contains(target[index].Key))
            {
                existing.Remove(target[index].Key);
                target.RemoveAt(index);
            }
        }

        for (var index = 0; index < desired.Count; index++)
        {
            var row = desired[index];
            if (!existing.TryGetValue(row.Key, out var current))
            {
                current = row;
                existing[row.Key] = current;
                target.Insert(index, current);
            }
            else
            {
                current.ReputationText = row.ReputationText;
                current.OfferCount = row.OfferCount;
                current.Offers = row.Offers;
                var currentIndex = target.IndexOf(current);
                if (currentIndex != index)
                    target.Move(currentIndex, index);
            }
        }
    }

    private void ReconcileAnyGroup(SellerGroupViewModel? desired)
    {
        if (desired is null)
        {
            AnyFactionGroup = null;
            return;
        }

        if (AnyFactionGroup is { Key: "any" } current)
        {
            current.OfferCount = desired.OfferCount;
            current.Offers = desired.Offers;
            return;
        }

        AnyFactionGroup = desired;
    }

    private void RebuildInstalled(AugmentationCatalogQueryResult catalog)
    {
        Installed.Clear();
        var installed = catalog.Installed.IsDefault ? [] : catalog.Installed;
        foreach (var entry in installed)
        {
            var name = offersById.TryGetValue(entry.Id, out var offer) ? offer.Name : entry.Id;
            Installed.Add(new InstalledAugmentationViewModel(name, $"Level {entry.Level}"));
        }
    }

    private void RebuildEscrow(AugmentationCatalogQueryResult catalog)
    {
        QueuedItems.Clear();
        var queued = catalog.Queued.IsDefault ? [] : catalog.Queued;
        foreach (var id in queued)
        {
            var name = offersById.TryGetValue(id, out var offer) ? offer.Name : id;
            QueuedItems.Add(name);
        }

        QueuedCount = QueuedItems.Count;
        InstalledCount = Installed.Count;
        InstallCount = catalog.InstallCount;
        HasQueued = QueuedCount > 0;
        SummaryText = $"{QueuedCount} queued · {InstalledCount} installed · {InstallCount} installations";
        SetContextStatus(SummaryText);
    }

    private void RebuildInstallPreview(AugmentationCatalogQueryResult catalog)
    {
        InstallLevels.Clear();
        var resulting = catalog.InstalledAfterInstallation;
        var rows = new List<InstallLevelViewModel>();
        if (!resulting.IsEmpty)
        {
            foreach (var (id, level) in resulting.OrderBy(pair =>
                         offersById.TryGetValue(pair.Key, out var offer) ? offer.Name : pair.Key,
                     StringComparer.OrdinalIgnoreCase))
            {
                if (level <= 0)
                    continue;
                var name = offersById.TryGetValue(id, out var offer) ? offer.Name : id;
                rows.Add(new InstallLevelViewModel(name, $"Level {level}"));
            }
        }
        foreach (var row in rows)
            InstallLevels.Add(row);

        FavorPreview.Clear();
        var factionIds = catalog.FavorBeforeInstallation.Keys
            .Concat(catalog.FavorAfterInstallation.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(id => (
                Id: id,
                Name: factionsById.TryGetValue(id, out var faction) ? faction.Name : id,
                Before: catalog.FavorBeforeInstallation.GetValueOrDefault(id),
                After: catalog.FavorAfterInstallation.GetValueOrDefault(id)))
            .Where(row => row.Before > 0d || row.After > 0d)
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        foreach (var row in factionIds)
        {
            FavorPreview.Add(new FavorPreviewRowViewModel(
                row.Name,
                row.Before.ToString("0.##", CultureInfo.InvariantCulture),
                row.After.ToString("0.##", CultureInfo.InvariantCulture)));
        }
    }

    private void RefreshAllOfferStates()
    {
        foreach (var offer in AllGroups().SelectMany(group => group.Offers))
            RefreshOfferState(offer);
    }

    private void RefreshOfferState(OfferViewModel offer)
    {
        var effective = offer.QueriedAvailability;
        if (offer.QueriedAvailability != AugmentationAvailability.AlreadyOwned &&
            offer.Section == SellerGroupSection.Other)
        {
            effective = AugmentationAvailability.NeedsFactionMembership;
        }
        else if (offer.Section == SellerGroupSection.Joined &&
                 offer.QueriedAvailability is not (AugmentationAvailability.AlreadyOwned
                     or AugmentationAvailability.NeedsFactionMembership
                     or AugmentationAvailability.MissingPrerequisites))
        {
            var reputation = offer.GroupSellerId is not null &&
                             factionsById.TryGetValue(offer.GroupSellerId, out var groupSeller)
                ? groupSeller.Reputation
                : 0d;
            if (reputation < offer.ReputationRequired)
                effective = AugmentationAvailability.NeedsReputation;
            else if (money < offer.Price)
                effective = AugmentationAvailability.NeedsMoney;
            else
                effective = AugmentationAvailability.Available;
        }
        else if (offer.Section == SellerGroupSection.Any &&
                 offer.QueriedAvailability is AugmentationAvailability.Available or AugmentationAvailability.NeedsMoney)
        {
            effective = money >= offer.Price
                ? AugmentationAvailability.Available
                : AugmentationAvailability.NeedsMoney;
        }

        var hasJoin = false;
        var joinText = string.Empty;
        var joinTarget = string.Empty;
        var stateText = effective switch
        {
            AugmentationAvailability.Available => "Available",
            AugmentationAvailability.NeedsMoney => string.Create(
                CultureInfo.InvariantCulture,
                $"${Math.Max(0m, offer.Price - money):N0} short"),
            AugmentationAvailability.NeedsReputation => ReputationShortfallText(offer),
            AugmentationAvailability.MissingPrerequisites => MissingPrerequisiteText(offer),
            AugmentationAvailability.AlreadyOwned => offer.QueuedCount > 0 ? "In escrow" : "Installed",
            AugmentationAvailability.NeedsFactionMembership => BuildJoinText(offer, out hasJoin, out joinText, out joinTarget),
            _ => effective.ToString()
        };

        offer.StateText = stateText;
        offer.CanBuy = effective == AugmentationAvailability.Available &&
                       offer.Section is SellerGroupSection.Joined or SellerGroupSection.Any &&
                       HasPurchaseUnlock &&
                       !IsBusy &&
                       IsActive;
        offer.HasJoinLink = hasJoin;
        offer.JoinText = joinText;
        offer.JoinTarget = joinTarget;
        offer.CanLink = hasJoin &&
                        joinFaction is not null &&
                        HasFactionsInspect &&
                        !IsBusy &&
                        IsActive;
        offer.JoinHint = !hasJoin
            ? string.Empty
            : joinFaction is null
                ? "The Factions page is unavailable."
                : !HasFactionsInspect
                    ? "Requires the Factions page."
                    : string.Empty;
    }

    private string ReputationShortfallText(OfferViewModel offer)
    {
        var reputationId = offer.Section == SellerGroupSection.Joined && offer.GroupSellerId is not null
            ? offer.GroupSellerId
            : offer.ResolvedSellerId;
        var reputation = !string.IsNullOrWhiteSpace(reputationId) &&
                         factionsById.TryGetValue(reputationId, out var seller)
            ? seller.Reputation
            : 0d;
        var shortfall = Math.Max(0d, offer.ReputationRequired - reputation);
        return string.Create(CultureInfo.InvariantCulture, $"Needs {shortfall:0.##} more reputation");
    }

    private string MissingPrerequisiteText(OfferViewModel offer)
    {
        foreach (var prerequisiteId in offer.Prerequisites)
        {
            if (!offersById.TryGetValue(prerequisiteId, out var prerequisite))
                return $"Needs {prerequisiteId} first";
            if (prerequisite.InstalledLevel == 0 && prerequisite.QueuedCount == 0)
                return $"Needs {prerequisite.Name} first";
        }
        return offer.Prerequisites.Length > 0 ? $"Needs {offer.Prerequisites[0]} first" : "Needs prerequisites first";
    }

    private static string BuildJoinText(
        OfferViewModel offer,
        out bool hasJoin,
        out string joinText,
        out string joinTarget)
    {
        hasJoin = true;
        if (offer.Section == SellerGroupSection.Other)
        {
            joinText = $"Join {offer.GroupSellerName}";
            joinTarget = offer.GroupSellerId ?? string.Empty;
        }
        else if (offer.IsRepeatable && string.IsNullOrWhiteSpace(offer.ResolvedSellerId))
        {
            joinText = "Join any faction";
            joinTarget = string.Empty;
        }
        else
        {
            joinText = $"Join {offer.SellerName}";
            joinTarget = offer.ResolvedSellerId;
        }
        return joinText;
    }

    private void RefreshInstallState()
    {
        NotifyInstallState();
    }

    private void NotifyInstallState()
    {
        OnPropertyChanged(nameof(CanInstall));
        OnPropertyChanged(nameof(CanConfirmInstall));
        OnPropertyChanged(nameof(InstallDisabledReason));
        OnPropertyChanged(nameof(HasInstallDisabledReason));
    }

    private IEnumerable<SellerGroupViewModel> AllGroups()
    {
        foreach (var group in JoinedGroups)
            yield return group;
        if (AnyFactionGroup is not null)
            yield return AnyFactionGroup;
        foreach (var group in OtherGroups)
            yield return group;
    }

    private SellerGroupViewModel? FindSellerGroup(string factionId) =>
        JoinedGroups.Concat(OtherGroups).FirstOrDefault(group =>
            string.Equals(group.SellerId, factionId, StringComparison.OrdinalIgnoreCase));

    private static string ReputationText(double reputation) =>
        string.Create(CultureInfo.InvariantCulture, $"{reputation:0.##} reputation");

    private void ApplyGroupSelection()
    {
        var selected = SelectedGroup;
        foreach (var group in AllGroups())
            group.IsSelected = ReferenceEquals(group, selected);
        Offers.Clear();
        if (selected is not null)
        {
            foreach (var offer in selected.Offers)
                Offers.Add(offer);
        }
        RefreshAllOfferStates();
    }

    partial void OnSelectedGroupChanged(SellerGroupViewModel? value) => ApplyGroupSelection();

    partial void OnAnyFactionGroupChanged(SellerGroupViewModel? value) =>
        OnPropertyChanged(nameof(HasAnyFactionGroup));
}
