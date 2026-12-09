using System.Collections.ObjectModel;
using System.Reactive.Linq;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Core.GameRuntime.Queries;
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
    private BotnetConfigurationView? configuration;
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
    [ObservableProperty] public partial bool CanPurchaseNode { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "Botnet ready.";

    /// <summary>
    /// The collection and its item instances remain stable between simulation ticks.
    /// Only actual node-property changes raise notifications to WPF.
    /// </summary>
    public ObservableCollection<BotnetNodeViewModel> Nodes { get; } = [];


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
        if (!ReferenceEquals(session.Current, game))
            return;

        if (game is not IGameQueries queries)
        {
            System.Diagnostics.Trace.TraceError("The active game does not provide typed queries.");
            return;
        }

        gameSubscription?.Dispose();
        configuration = null;
        gameSubscription = game.Views
            .ObserveOn(new DispatcherSynchronizationContext(dispatcher))
            .Subscribe(_ => Refresh(), error => System.Diagnostics.Trace.TraceError("Botnet view stream failed: {0}", error));
        Refresh();
        _ = LoadConfigurationAsync(game, queries);
    }

    private async Task LoadConfigurationAsync(IGame game, IGameQueries queries)
    {

        try
        {
            var result = await queries.QueryAsync(new GetBotnetConfigurationQuery()).ConfigureAwait(false);
            if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                return;

            _ = dispatcher.BeginInvoke(() =>
            {
                if (Volatile.Read(ref disposed) != 0 || !ReferenceEquals(game, session.Current))
                    return;

                configuration = result;
                Refresh();
            });
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            System.Diagnostics.Trace.TraceError("Could not load botnet configuration: {0}", exception);
        }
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
        CanPurchaseNode = PlayerMoney >= NextNodeCost;

        // Keep the ItemsControl's item containers and buttons alive across ticks.
        while (Nodes.Count < botnet.Nodes.Length)
            Nodes.Add(new BotnetNodeViewModel());
        while (Nodes.Count > botnet.Nodes.Length)
            Nodes.RemoveAt(Nodes.Count - 1);

        for (var index = 0; index < botnet.Nodes.Length; index++)
            Nodes[index].Update(botnet.Nodes[index], PlayerMoney, configuration);
    }
}

/// <summary>Stable, mutable presentation item for one botnet node.</summary>
public sealed class BotnetNodeViewModel : ObservableObject
{
    private int index;
    private int nodeNumber;
    private int level;
    private int ram;
    private int cores;
    private double productionPerSecond;
    private decimal? levelUpgradeCost;
    private decimal? ramUpgradeCost;
    private decimal? coresUpgradeCost;
    private bool canUpgradeLevel;
    private bool canUpgradeRam;
    private bool canUpgradeCores;
    private string levelUpgradeLabel = "Upgrade level";
    private string ramUpgradeLabel = "Upgrade RAM";
    private string coresUpgradeLabel = "Upgrade cores";
    private string levelUpgradeDescription = "Increases the node's production level.";
    private string ramUpgradeDescription = "Doubles the node's RAM and increases production.";
    private string coresUpgradeDescription = "Adds a core and increases production.";
    private int maximumLevel = 200;
    private int maximumRam = 64;
    private int maximumCores = 16;

    public int Index { get => index; private set => SetProperty(ref index, value); }
    public int NodeNumber { get => nodeNumber; private set => SetProperty(ref nodeNumber, value); }
    public int Level { get => level; private set { if (SetProperty(ref level, value)) OnPropertyChanged(nameof(LevelDisplay)); } }
    public string LevelDisplay => $"Level {Level} / {MaximumLevel}";
    public int Ram { get => ram; private set { if (SetProperty(ref ram, value)) OnPropertyChanged(nameof(RamDisplay)); } }
    public string RamDisplay => $"RAM {Ram} GB / {MaximumRam} GB";
    public int Cores { get => cores; private set { if (SetProperty(ref cores, value)) OnPropertyChanged(nameof(CoresDisplay)); } }
    public string CoresDisplay => $"Cores {Cores} / {MaximumCores}";
    public double ProductionPerSecond { get => productionPerSecond; private set => SetProperty(ref productionPerSecond, value); }

    public decimal? LevelUpgradeCost { get => levelUpgradeCost; private set => SetProperty(ref levelUpgradeCost, value); }
    public decimal? RamUpgradeCost { get => ramUpgradeCost; private set => SetProperty(ref ramUpgradeCost, value); }
    public decimal? CoresUpgradeCost { get => coresUpgradeCost; private set => SetProperty(ref coresUpgradeCost, value); }

    public bool CanUpgradeLevel { get => canUpgradeLevel; private set => SetProperty(ref canUpgradeLevel, value); }
    public bool CanUpgradeRam { get => canUpgradeRam; private set => SetProperty(ref canUpgradeRam, value); }
    public bool CanUpgradeCores { get => canUpgradeCores; private set => SetProperty(ref canUpgradeCores, value); }

    public string LevelUpgradeLabel { get => levelUpgradeLabel; private set => SetProperty(ref levelUpgradeLabel, value); }
    public string RamUpgradeLabel { get => ramUpgradeLabel; private set => SetProperty(ref ramUpgradeLabel, value); }
    public string CoresUpgradeLabel { get => coresUpgradeLabel; private set => SetProperty(ref coresUpgradeLabel, value); }
    public string LevelUpgradeDescription { get => levelUpgradeDescription; private set => SetProperty(ref levelUpgradeDescription, value); }
    public string RamUpgradeDescription { get => ramUpgradeDescription; private set => SetProperty(ref ramUpgradeDescription, value); }
    public string CoresUpgradeDescription { get => coresUpgradeDescription; private set => SetProperty(ref coresUpgradeDescription, value); }
    public int MaximumLevel { get => maximumLevel; private set { if (SetProperty(ref maximumLevel, value)) OnPropertyChanged(nameof(LevelDisplay)); } }
    public int MaximumRam { get => maximumRam; private set { if (SetProperty(ref maximumRam, value)) OnPropertyChanged(nameof(RamDisplay)); } }
    public int MaximumCores { get => maximumCores; private set { if (SetProperty(ref maximumCores, value)) OnPropertyChanged(nameof(CoresDisplay)); } }

    internal void Update(GameBotnetNodeView view, decimal playerMoney, BotnetConfigurationView? configuration)
    {
        Index = view.Index;
        NodeNumber = view.Index + 1;
        Level = view.Level;
        Ram = view.Ram;
        Cores = view.Cores;
        ProductionPerSecond = view.ProductionPerSecond;
        LevelUpgradeCost = view.LevelUpgradeCost;
        RamUpgradeCost = view.RamUpgradeCost;
        CoresUpgradeCost = view.CoresUpgradeCost;
        CanUpgradeLevel = view.LevelUpgradeCost is { } levelCost && playerMoney >= levelCost;
        CanUpgradeRam = view.RamUpgradeCost is { } ramCost && playerMoney >= ramCost;
        CanUpgradeCores = view.CoresUpgradeCost is { } coresCost && playerMoney >= coresCost;

        var settings = configuration;
        MaximumLevel = settings?.MaximumLevel ?? 200;
        MaximumRam = settings?.MaximumRam ?? 64;
        MaximumCores = settings?.MaximumCores ?? 16;
        LevelUpgradeLabel = LevelUpgradeCost is { } levelCostValue
            ? $"{settings?.LevelUpgradeLabel ?? "Upgrade level"} — ${levelCostValue:N0}"
            : "Level maxed";
        RamUpgradeLabel = RamUpgradeCost is { } ramCostValue
            ? $"{settings?.RamUpgradeLabel ?? "Upgrade RAM"} — ${ramCostValue:N0}"
            : "RAM maxed";
        CoresUpgradeLabel = CoresUpgradeCost is { } coresCostValue
            ? $"{settings?.CoresUpgradeLabel ?? "Upgrade cores"} — ${coresCostValue:N0}"
            : "Cores maxed";
        LevelUpgradeDescription = settings?.LevelUpgradeDescription ?? "Increases the node's production level.";
        RamUpgradeDescription = settings?.RamUpgradeDescription ?? "Doubles the node's RAM and increases production.";
        CoresUpgradeDescription = settings?.CoresUpgradeDescription ?? "Adds a core and increases production.";
    }
}
