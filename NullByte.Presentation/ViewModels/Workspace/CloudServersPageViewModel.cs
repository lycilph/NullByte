using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

/// <summary>Presentation model for the player-owned cloud server management page.</summary>
public sealed partial class CloudServersPageViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private CloudServersView? cloudState;
    private IGame? subscribedGame;
    private bool isActive;
    private int disposed;

    public CloudServersPageViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
    }

    [ObservableProperty] public partial int ServerCount { get; set; }
    [ObservableProperty] public partial int MaximumCount { get; set; } = 5;
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }
    [ObservableProperty] public partial bool CanPurchaseServer { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "Cloud servers ready.";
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

    partial void OnPlayerMoneyChanged(decimal value) => UpdateCanPurchase();

    partial void OnServerCountChanged(int value) => OnPropertyChanged(nameof(ServerCountDisplay));

    partial void OnMaximumCountChanged(int value) => OnPropertyChanged(nameof(ServerCountDisplay));

    [RelayCommand]
    private async Task PurchaseServerAsync()
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new PurchaseCloudServerCommand(NewHostname.Trim(), SelectedRamTier),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the purchase completed.";
                return;
            }

            Status = result.IsSuccess
                ? $"Cloud server '{result.Value!.Hostname}' purchased with {result.Value.RamGb} GB RAM for ${result.Value.Cost:N2}."
                : result.Message ?? "Cloud server purchase was rejected.";

            if (result.IsSuccess)
            {
                NewHostname = string.Empty;
                await RefreshCloudStateAsync(game);
            }
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    [RelayCommand]
    private async Task UpgradeServerAsync(Guid serverId)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new UpgradeCloudServerCommand(serverId),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the upgrade completed.";
                return;
            }

            Status = result.IsSuccess
                ? $"'{result.Value!.Hostname}' upgraded to {result.Value.RamGb} GB RAM for ${result.Value.Cost:N2}."
                : result.Message ?? "Upgrade was rejected.";

            if (result.IsSuccess)
                await RefreshCloudStateAsync(game);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    [RelayCommand]
    private async Task RenameServerAsync(CloudServerItemViewModel? item)
    {
        if (item is null) return;
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new RenameCloudServerCommand(item.Id, item.NewHostname.Trim()),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the rename completed.";
                return;
            }

            Status = result.IsSuccess
                ? $"Renamed cloud server to '{result.Value!.Hostname}'."
                : result.Message ?? "Rename was rejected.";

            if (result.IsSuccess)
                await RefreshCloudStateAsync(game);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        isActive = false;
        gameSubscription?.Dispose();
        gameSubscription = null;
    }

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
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0 || !isActive) return;
        if (dispatcher.CheckAccess())
            SubscribeToGame(game);
        else
            _ = dispatcher.BeginInvoke(() =>
            {
                if (ReferenceEquals(session.Current, game))
                    SubscribeToGame(game);
            });
    }

    private void SubscribeToGame(IGame game)
    {
        if (!isActive || !ReferenceEquals(session.Current, game))
            return;

        if (game is not IGameQueries queries)
        {
            System.Diagnostics.Trace.TraceError("The active game does not provide typed queries.");
            return;
        }

        if (ReferenceEquals(subscribedGame, game) && gameSubscription is not null)
            return;

        gameSubscription?.Dispose();
        subscribedGame = game;
        cloudState = null;
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(_ => Refresh(), error => System.Diagnostics.Trace.TraceError("Cloud server view stream failed: {0}", error));
        Refresh();
        _ = RefreshCloudStateAsync(game, queries);
    }

    private void Refresh()
    {
        if (Volatile.Read(ref disposed) != 0) return;

        PlayerMoney = session.Current.Current.PlayerMoney;
        UpdateCanPurchase();
        foreach (var server in Servers)
            server.UpdateAffordability(PlayerMoney);
    }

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
        if (game is not IGameQueries queries)
            return;

        await RefreshCloudStateAsync(game, queries).ConfigureAwait(false);
    }

    private async Task RefreshCloudStateAsync(IGame game, IGameQueries queries)
    {
        try
        {
            var result = await queries.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
            if (Volatile.Read(ref disposed) != 0 || !isActive || !ReferenceEquals(game, session.Current))
                return;

            await dispatcher.InvokeAsync(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || !isActive || !ReferenceEquals(game, session.Current))
                    return;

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
