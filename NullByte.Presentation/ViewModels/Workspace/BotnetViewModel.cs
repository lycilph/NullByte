using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Sessions;
using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime.Views;

namespace NullByte.ViewModels.Workspace;

/// <summary>Presentation model for the independent botnet management page.</summary>
public partial class BotnetViewModel : ObservableObject, IDisposable
{
    private readonly IGameSession session;
    private readonly Dispatcher dispatcher;
    private IDisposable? gameSubscription;
    private int disposed;

    public BotnetViewModel(IGameSession session)
    {
        this.session = session ?? throw new ArgumentNullException(nameof(session));
        dispatcher = Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher;
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
    }

    [ObservableProperty] public partial int NodeCount { get; set; }
    [ObservableProperty] public partial double TotalEarned { get; set; }
    [ObservableProperty] public partial double ProductionPerSecond { get; set; }
    [ObservableProperty] public partial decimal NextNodeCost { get; set; }
    [ObservableProperty] public partial decimal PlayerMoney { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "Botnet ready.";

    /// <summary>
    /// The collection and its item instances remain stable between simulation ticks.
    /// Only actual node-property changes raise notifications to WPF.
    /// </summary>
    public ObservableCollection<BotnetNodeViewModel> Nodes { get; } = [];

    public bool CanPurchaseNode => PlayerMoney >= NextNodeCost;

    [RelayCommand]
    private async Task PurchaseNodeAsync()
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new PurchaseBotnetNodeCommand(),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the purchase completed.";
                return;
            }
            Status = result.IsSuccess
                ? $"Node {result.Value!.NodeIndex + 1} purchased for ${result.Value.Cost:N2}."
                : result.Message ?? "Node purchase was rejected.";
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            Status = exception.Message;
        }
    }

    [RelayCommand]
    private Task UpgradeLevelAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeType.Level);

    [RelayCommand]
    private Task UpgradeRamAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeType.Ram);

    [RelayCommand]
    private Task UpgradeCoresAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeType.Cores);

    private async Task UpgradeAsync(int nodeIndex, BotnetUpgradeType kind)
    {
        var game = session.Current;
        try
        {
            var result = await game.SubmitAsync(
                new UpgradeBotnetNodeCommand(nodeIndex, kind),
                new Actor(ActorKind.Ui, string.Empty));
            if (!ReferenceEquals(game, session.Current))
            {
                Status = "The active game changed before the upgrade completed.";
                return;
            }
            Status = result.IsSuccess
                ? $"Node {nodeIndex + 1}: {kind} upgraded for ${result.Value!.Cost:N2}."
                : result.Message ?? "Upgrade was rejected.";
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
        gameSubscription?.Dispose();
    }

    private void OnSessionChanged(IGame game)
    {
        if (Volatile.Read(ref disposed) != 0) return;
        if (dispatcher.CheckAccess()) SubscribeToGame(game);
        else dispatcher.BeginInvoke(() => SubscribeToGame(game));
    }

    private void SubscribeToGame(IGame game)
    {
        gameSubscription?.Dispose();
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(_ => Refresh(), error => System.Diagnostics.Trace.TraceError("Botnet view stream failed: {0}", error));
        Refresh();
    }

    private void Refresh()
    {
        if (Volatile.Read(ref disposed) != 0) return;
        var view = session.Current.Current;
        var botnet = view.Botnet;

        NodeCount = botnet.NodeCount;
        TotalEarned = botnet.TotalEarned;
        ProductionPerSecond = botnet.ProductionPerSecond;
        NextNodeCost = botnet.NextNodeCost;
        PlayerMoney = view.PlayerMoney;
        OnPropertyChanged(nameof(CanPurchaseNode));

        // Keep the ItemsControl's item containers and buttons alive across ticks.
        while (Nodes.Count < botnet.Nodes.Length)
            Nodes.Add(new BotnetNodeViewModel());
        while (Nodes.Count > botnet.Nodes.Length)
            Nodes.RemoveAt(Nodes.Count - 1);

        for (var index = 0; index < botnet.Nodes.Length; index++)
            Nodes[index].Update(botnet.Nodes[index], PlayerMoney);
    }
}

/// <summary>Stable, mutable presentation item for one botnet node.</summary>
public sealed class BotnetNodeViewModel : ObservableObject
{
    public int Index { get => field; private set => SetProperty(ref field, value); }
    public int Level { get => field; private set => SetProperty(ref field, value); }
    public int Ram { get => field; private set => SetProperty(ref field, value); }
    public int Cores { get => field; private set => SetProperty(ref field, value); }
    public double ProductionPerSecond { get => field; private set => SetProperty(ref field, value); }

    public decimal? LevelUpgradeCost { get => field; private set => SetProperty(ref field, value); }
    public decimal? RamUpgradeCost { get => field; private set => SetProperty(ref field, value); }
    public decimal? CoresUpgradeCost { get => field; private set => SetProperty(ref field, value); }

    public bool CanUpgradeLevel { get; private set; }
    public bool CanUpgradeRam { get; private set; }
    public bool CanUpgradeCores { get; private set; }

    public string LevelUpgradeLabel => LevelUpgradeCost is { } cost ? $"Upgrade level — ${cost:N0}" : "Level maxed";
    public string RamUpgradeLabel => RamUpgradeCost is { } cost ? $"Upgrade RAM — ${cost:N0}" : "RAM maxed";
    public string CoresUpgradeLabel => CoresUpgradeCost is { } cost ? $"Upgrade cores — ${cost:N0}" : "Cores maxed";

    internal void Update(GameBotnetNodeView view, decimal playerMoney)
    {
        Index = view.Index;
        Level = view.Level;
        Ram = view.Ram;
        Cores = view.Cores;
        ProductionPerSecond = view.ProductionPerSecond;
        LevelUpgradeCost = view.LevelUpgradeCost;
        RamUpgradeCost = view.RamUpgradeCost;
        CoresUpgradeCost = view.CoresUpgradeCost;

        SetProperty(ref field, view.LevelUpgradeCost is { } levelCost && playerMoney >= levelCost, nameof(CanUpgradeLevel));
        SetProperty(ref field, view.RamUpgradeCost is { } ramCost && playerMoney >= ramCost, nameof(CanUpgradeRam));
        SetProperty(ref field, view.CoresUpgradeCost is { } coresCost && playerMoney >= coresCost, nameof(CanUpgradeCores));

        OnPropertyChanged(nameof(LevelUpgradeLabel));
        OnPropertyChanged(nameof(RamUpgradeLabel));
        OnPropertyChanged(nameof(CoresUpgradeLabel));
    }

    private bool field;
}
