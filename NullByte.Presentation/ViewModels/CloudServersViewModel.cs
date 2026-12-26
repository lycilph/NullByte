using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using System.Collections.Immutable;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed partial class CloudServersViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ViewProjection projection;
    private readonly Dictionary<ServerId, CloudServerItemViewModel> items = [];
    private CloudServersView? lastCloudView;
    private int serverCount;
    private int maximumCount = 0;
    private decimal money;
    private IReadOnlyList<int> ramTiers = [];
    private ImmutableArray<decimal?> purchaseCosts = [];
    private int refreshVersion;
    private int viewRevision;
    private bool initialized;

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PurchaseHostname { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int SelectedRamGb { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<int> RamTiers { get; set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CloudServerItemViewModel> Servers { get; set; } = [];

    [ObservableProperty]
    public partial string ServerCountDisplay { get; set; } = "0/0";

    [ObservableProperty]
    public partial string MoneyDisplay { get; set; } = "$0.00";

    [ObservableProperty]
    public partial string PurchaseCostDisplay { get; set; } = "unavailable";

    [ObservableProperty]
    public partial decimal? SelectedPurchaseCost { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PurchaseCommand))]
    public partial bool CanPurchase { get; set; }

    public CloudServersViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.game = game;
        projection = ViewProjection.Bind(game, dispatcher, static view => view, Apply);
    }

    public void Dispose()
    {
        projection.Dispose();
        items.Clear();
    }

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        if (projection.IsDisposed)
            return;

        var version = Interlocked.Increment(ref refreshVersion);
        try
        {
            var cloud = await game.QueryAsync(new GetCloudServersQuery(), cancellationToken).ConfigureAwait(false);
            var cloudView = ToView(cloud);
            projection.TryPost(() =>
            {
                if (version != Volatile.Read(ref refreshVersion))
                    return;

                lastCloudView = cloudView;
                ApplyCloudView(cloudView);
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
        }
    }

    [RelayCommand(CanExecute = nameof(CanPurchase))]
    private async Task PurchaseAsync()
    {
        if (!CanPurchase)
            return;

        Status = string.Empty;
        var revision = Volatile.Read(ref viewRevision);
        var result = await game.SendAsync(
            new PurchaseCloudServerCommand(PurchaseHostname.Trim(), SelectedRamGb),
            Actor.Ui).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            Status = result.Message ?? "Unable to purchase the cloud server.";
            return;
        }

        var server = result.Value!;
        Status = string.Create(
            CultureInfo.InvariantCulture,
            $"Purchased cloud server {server.Hostname} ({server.RamGb} GB) for ${server.Cost:N0}.");
        PurchaseHostname = string.Empty;
        if (revision == Volatile.Read(ref viewRevision))
            await RefreshAsync().ConfigureAwait(true);
    }

    private async Task UpgradeServerAsync(ServerId serverId)
    {
        Status = string.Empty;
        var revision = Volatile.Read(ref viewRevision);
        var result = await game.SendAsync(new UpgradeCloudServerCommand(serverId), Actor.Ui).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            Status = result.Message ?? "Unable to upgrade the cloud server.";
            return;
        }

        var server = result.Value!;
        Status = string.Create(
            CultureInfo.InvariantCulture,
            $"Upgraded cloud server {server.Hostname} to {server.RamGb} GB for ${server.Cost:N0}.");
        if (revision == Volatile.Read(ref viewRevision))
            await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RenameServerAsync(ServerId serverId, string newHostname)
    {
        Status = string.Empty;
        var revision = Volatile.Read(ref viewRevision);
        var result = await game.SendAsync(
            new RenameCloudServerCommand(serverId, newHostname),
            Actor.Ui).ConfigureAwait(true);
        if (!result.IsSuccess)
        {
            Status = result.Message ?? "Unable to rename the cloud server.";
            return;
        }

        Status = $"Renamed cloud server to {result.Value!.Hostname}.";
        if (revision == Volatile.Read(ref viewRevision))
            await RefreshAsync().ConfigureAwait(true);
    }

    private void Apply(GameView view)
    {
        var previousCloud = lastCloudView;
        var cloud = view.CloudServers;
        var cloudChanged = !CloudDataEquals(previousCloud, cloud);
        money = view.Player.Money;
        MoneyDisplay = string.Create(CultureInfo.InvariantCulture, $"${view.Player.Money:N2}");
        Interlocked.Increment(ref refreshVersion);
        Interlocked.Increment(ref viewRevision);
        lastCloudView = cloud;
        ApplyCloudView(cloud);

        var wasInitialized = initialized;
        initialized = true;
        if (wasInitialized && cloudChanged)
            _ = RefreshAsync();
    }

    private void ApplyCloudView(CloudServersView? cloud)
    {
        var tiers = cloud is null || cloud.RamTiers.IsDefault
            ? []
            : cloud.RamTiers;
        if (!ramTiers.SequenceEqual(tiers))
        {
            ramTiers = tiers.ToArray();
            RamTiers = ramTiers;
        }
        if (ramTiers.Count > 0 && !ramTiers.Contains(SelectedRamGb))
        {
            SelectedRamGb = ramTiers[0];
        }
        else if (ramTiers.Count == 0 && SelectedRamGb != 0)
        {
            SelectedRamGb = 0;
        }

        serverCount = cloud?.ServerCount ?? 0;
        maximumCount = cloud?.MaximumCount ?? 0;
        purchaseCosts = cloud is null || cloud.PurchaseCosts.IsDefault
            ? []
            : cloud.PurchaseCosts;
        ServerCountDisplay = string.Create(
            CultureInfo.InvariantCulture,
            $"{serverCount}/{maximumCount}");

        var views = cloud is null || cloud.Servers.IsDefault
            ? []
            : cloud.Servers
                .OrderBy(server => server.Hostname, StringComparer.OrdinalIgnoreCase)
                .ThenBy(server => server.ServerId.Value)
                .ToArray();
        var present = new HashSet<ServerId>();
        var nextItems = new List<CloudServerItemViewModel>(views.Length);
        foreach (var server in views)
        {
            present.Add(server.ServerId);
            if (!items.TryGetValue(server.ServerId, out var item))
            {
                item = new CloudServerItemViewModel(server.ServerId, UpgradeServerAsync, RenameServerAsync);
                items.Add(server.ServerId, item);
            }

            item.Update(server, money);
            nextItems.Add(item);
        }

        foreach (var removed in items.Keys.Where(serverId => !present.Contains(serverId)).ToArray())
            items.Remove(removed);

        if (!Servers.SequenceEqual(nextItems))
            Servers = nextItems;

        UpdatePurchaseState();
    }

    partial void OnPurchaseHostnameChanged(string value) => UpdatePurchaseState();

    partial void OnSelectedRamGbChanged(int value) => UpdatePurchaseState();

    private void UpdatePurchaseState()
    {
        var tierIndex = IndexOfTier(SelectedRamGb);
        SelectedPurchaseCost = tierIndex >= 0 && tierIndex < purchaseCosts.Length
            ? purchaseCosts[tierIndex]
            : null;

        if (serverCount >= maximumCount)
            PurchaseCostDisplay = "limit reached";
        else if (SelectedPurchaseCost is { } cost)
            PurchaseCostDisplay = string.Create(CultureInfo.InvariantCulture, $"${cost:N0}");
        else
            PurchaseCostDisplay = "unavailable";

        CanPurchase = !string.IsNullOrWhiteSpace(PurchaseHostname) &&
            serverCount < maximumCount &&
            SelectedPurchaseCost is { } selectedCost &&
            money >= selectedCost;
    }

    private int IndexOfTier(int ramGb)
    {
        for (var index = 0; index < ramTiers.Count; index++)
        {
            if (ramTiers[index] == ramGb)
                return index;
        }

        return -1;
    }

    private static CloudServersView ToView(CloudServersQueryResult cloud) =>
        new(
            cloud.ServerCount,
            cloud.MaximumCount,
            cloud.RamTiers,
            cloud.PurchaseCosts,
            cloud.Servers
                .Select(server => new CloudServerView(
                    server.ServerId,
                    server.Hostname,
                    server.RamGb,
                    server.NextRamGb,
                    server.NextUpgradeCost))
                .ToImmutableArray());

    private static bool CloudDataEquals(CloudServersView? left, CloudServersView? right)
    {
        if (ReferenceEquals(left, right))
            return true;
        if (left is null || right is null)
            return false;
        if (left.ServerCount != right.ServerCount ||
            left.MaximumCount != right.MaximumCount)
        {
            return false;
        }
        var leftTiers = left.RamTiers.IsDefault ? [] : left.RamTiers;
        var rightTiers = right.RamTiers.IsDefault ? [] : right.RamTiers;
        var leftCosts = left.PurchaseCosts.IsDefault ? [] : left.PurchaseCosts;
        var rightCosts = right.PurchaseCosts.IsDefault ? [] : right.PurchaseCosts;
        if (!leftTiers.SequenceEqual(rightTiers) ||
            !leftCosts.SequenceEqual(rightCosts))
        {
            return false;
        }
        var leftServers = left.Servers.IsDefault ? [] : left.Servers;
        var rightServers = right.Servers.IsDefault ? [] : right.Servers;
        if (leftServers.Length != rightServers.Length)
            return false;

        for (var index = 0; index < leftServers.Length; index++)
        {
            var first = leftServers[index];
            var second = rightServers[index];
            if (first.ServerId != second.ServerId ||
                !string.Equals(first.Hostname, second.Hostname, StringComparison.Ordinal) ||
                first.RamGb != second.RamGb ||
                first.NextRamGb != second.NextRamGb ||
                first.NextUpgradeCost != second.NextUpgradeCost)
            {
                return false;
            }
        }

        return true;
    }
}
