using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace;

/// <summary>Presentation model for the player-owned cloud server management page.</summary>
public sealed partial class CloudServersPageViewModel : GamePageViewModelBase
{
    private CloudServersView? cloudState;

    public CloudServersPageViewModel(IGameSession session) : base(session)
    {
        Status = "Cloud servers ready.";
    }

    [ObservableProperty] public partial int ServerCount { get; set; }
    [ObservableProperty] public partial int MaximumCount { get; set; } = 5;
    [ObservableProperty] public partial bool CanPurchaseServer { get; set; }
    [ObservableProperty] public partial string NewHostname { get; set; } = string.Empty;
    [ObservableProperty] public partial int SelectedRamTier { get; set; } = 8;

    public ObservableCollection<int> RamTiers { get; } = [8, 16, 32, 64, 128, 256];

    /// <summary>Stable, mutable presentation items, one per owned cloud server.</summary>
    public ObservableCollection<CloudServerItemViewModel> Servers { get; } = [];

    public decimal? SelectedPurchaseCost
    {
        get
        {
            if (cloudState is null) return null;
            var index = IndexOfTier(cloudState.RamTiers, SelectedRamTier);
            return index < 0 ? null : cloudState.PurchaseCosts.ElementAtOrDefault(index);
        }
    }

    public string ServerCountDisplay => $"{ServerCount} / {MaximumCount}";

    partial void OnSelectedRamTierChanged(int value)
    {
        OnPropertyChanged(nameof(SelectedPurchaseCost));
        UpdateCanPurchase();
    }

    partial void OnNewHostnameChanged(string value) => UpdateCanPurchase();

    partial void OnServerCountChanged(int value) => OnPropertyChanged(nameof(ServerCountDisplay));

    partial void OnMaximumCountChanged(int value) => OnPropertyChanged(nameof(ServerCountDisplay));

    [RelayCommand]
    private async Task PurchaseServerAsync()
    {
        var game = Session.Current;
        var result = await SubmitUiAsync(
            new PurchaseCloudServerCommand(NewHostname.Trim(), SelectedRamTier),
            "The active game changed before the purchase completed.");
        if (result is null) return;

        Status = result.IsSuccess
            ? $"Cloud server '{result.Value!.Hostname}' purchased with {result.Value.RamGb} GB RAM for ${result.Value.Cost:N2}."
            : result.Message ?? "Cloud server purchase was rejected.";

        if (result.IsSuccess)
        {
            NewHostname = string.Empty;
            await RefreshCloudStateAsync(game);
        }
    }

    [RelayCommand]
    private async Task UpgradeServerAsync(Guid serverId)
    {
        var game = Session.Current;
        var result = await SubmitUiAsync(
            new UpgradeCloudServerCommand(serverId),
            "The active game changed before the upgrade completed.");
        if (result is null) return;

        Status = result.IsSuccess
            ? $"'{result.Value!.Hostname}' upgraded to {result.Value.RamGb} GB RAM for ${result.Value.Cost:N2}."
            : result.Message ?? "Upgrade was rejected.";

        if (result.IsSuccess)
            await RefreshCloudStateAsync(game);
    }

    [RelayCommand]
    private async Task RenameServerAsync(CloudServerItemViewModel? item)
    {
        if (item is null) return;
        var game = Session.Current;
        var result = await SubmitUiAsync(
            new RenameCloudServerCommand(item.Id, item.NewHostname.Trim()),
            "The active game changed before the rename completed.");
        if (result is null) return;

        Status = result.IsSuccess
            ? $"Renamed cloud server to '{result.Value!.Hostname}'."
            : result.Message ?? "Rename was rejected.";

        if (result.IsSuccess)
            await RefreshCloudStateAsync(game);
    }

    protected override void OnGameBound(IGame game)
    {
        cloudState = null;
        Refresh();
        _ = RefreshCloudStateAsync(game);
    }

    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);
        UpdateCanPurchase();
        foreach (var server in Servers)
            server.UpdateAffordability(PlayerMoney);
    }

    private void Refresh() => OnViewChanged(Session.Current.Current);

    private void UpdateCanPurchase()
    {
        CanPurchaseServer = cloudState is not null
            && ServerCount < MaximumCount
            && !string.IsNullOrWhiteSpace(NewHostname)
            && SelectedPurchaseCost is { } cost
            && PlayerMoney >= cost;
    }

    private async Task RefreshCloudStateAsync(IGame game)
    {
        try
        {
            var result = await Session.Queries.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
            await ApplyAsync(game, () =>
            {
                cloudState = result;
                ServerCount = result.ServerCount;
                MaximumCount = result.MaximumCount;

                // Rebuilding the collection clears the ComboBox selection even when the
                // selected tier is re-added, and an unchanged SelectedRamTier raises no
                // notification to restore it. Only rebuild when the tiers actually
                // changed, and re-notify the (still valid) selection after a rebuild.
                if (!RamTiers.SequenceEqual(result.RamTiers))
                {
                    RamTiers.Clear();
                    foreach (var tier in result.RamTiers)
                        RamTiers.Add(tier);
                    if (RamTiers.Count > 0 && !RamTiers.Contains(SelectedRamTier))
                        SelectedRamTier = RamTiers[0];
                    else
                        OnPropertyChanged(nameof(SelectedRamTier));
                }

                OnPropertyChanged(nameof(SelectedPurchaseCost));
                Refresh();
                RefreshServers();
                UpdateCanPurchase();
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not refresh cloud server state: {0}", exception);
        }
    }

    private void RefreshServers()
    {
        if (cloudState is null) return;

        // The query is hostname-sorted, so a rename can change item order. Reconcile
        // by server identity rather than collection index to keep each item's edit
        // state attached to the server it belongs to.
        for (var index = 0; index < cloudState.Servers.Length; index++)
        {
            var server = cloudState.Servers[index];
            var existingIndex = -1;

            for (var candidateIndex = index; candidateIndex < Servers.Count; candidateIndex++)
            {
                if (Servers[candidateIndex].Id == server.Id)
                {
                    existingIndex = candidateIndex;
                    break;
                }
            }

            if (existingIndex >= 0)
            {
                if (existingIndex != index)
                    Servers.Move(existingIndex, index);
            }
            else
            {
                Servers.Insert(index, new CloudServerItemViewModel());
            }

            Servers[index].Update(server, PlayerMoney);
        }

        while (Servers.Count > cloudState.Servers.Length)
            Servers.RemoveAt(Servers.Count - 1);
    }

    private static int IndexOfTier(System.Collections.Immutable.ImmutableArray<int> tiers, int tier)
    {
        for (var i = 0; i < tiers.Length; i++)
        {
            if (tiers[i] == tier) return i;
        }

        return -1;
    }
}

/// <summary>Stable, mutable presentation item for one owned cloud server.</summary>
public sealed partial class CloudServerItemViewModel : ObservableObject
{
    [ObservableProperty] public partial Guid Id { get; set; }
    [ObservableProperty] public partial double RamGb { get; set; }
    [ObservableProperty] public partial int? NextRamGb { get; set; }
    [ObservableProperty] public partial decimal? NextUpgradeCost { get; set; }
    [ObservableProperty] public partial bool CanUpgrade { get; set; }
    [ObservableProperty] public partial string NewHostname { get; set; } = string.Empty;

    private string hostname = string.Empty;

    public string Hostname
    {
        get => hostname;
        private set
        {
            if (SetProperty(ref hostname, value))
            {
                OnPropertyChanged(nameof(RamDisplay));
                OnPropertyChanged(nameof(UpgradeLabel));
                OnPropertyChanged(nameof(CanRename));
            }
        }
    }

    public string RamDisplay => $"RAM {RamGb:N0} GB";

    public string UpgradeLabel => NextRamGb is { } next && NextUpgradeCost is { } cost
        ? $"Upgrade to {next} GB — ${cost:N0}"
        : "Max RAM";

    public bool CanRename => !string.IsNullOrWhiteSpace(NewHostname)
        && !string.Equals(NewHostname.Trim(), Hostname, StringComparison.Ordinal);

    partial void OnNextRamGbChanged(int? value) => OnPropertyChanged(nameof(UpgradeLabel));

    partial void OnNextUpgradeCostChanged(decimal? value)
    {
        OnPropertyChanged(nameof(UpgradeLabel));
        UpdateAffordabilityCore();
    }

    partial void OnNewHostnameChanged(string value) => OnPropertyChanged(nameof(CanRename));

    internal void UpdateAffordability(decimal playerMoney)
    {
        currentMoney = playerMoney;
        UpdateAffordabilityCore();
    }

    internal void Update(CloudServerView view, decimal playerMoney)
    {
        var previousHostname = Hostname;
        Id = view.Id;
        Hostname = view.Hostname;
        RamGb = view.RamGb;
        NextRamGb = view.NextRamGb;
        NextUpgradeCost = view.NextUpgradeCost;
        if (string.IsNullOrWhiteSpace(NewHostname) || string.Equals(NewHostname, previousHostname, StringComparison.Ordinal))
            NewHostname = view.Hostname;
        UpdateAffordability(playerMoney);
        OnPropertyChanged(nameof(CanRename));
    }

    private decimal currentMoney;

    private void UpdateAffordabilityCore() =>
        CanUpgrade = NextRamGb is not null && NextUpgradeCost is { } cost && currentMoney >= cost;
}
