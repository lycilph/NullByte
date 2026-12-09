using System.Collections.Immutable;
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
using NullByte.Domain.Botnet;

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
    [ObservableProperty] public partial ImmutableArray<GameBotnetNodeView> Nodes { get; set; } = [];
    [ObservableProperty] public partial string Status { get; set; } = "Botnet ready.";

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
    private Task UpgradeLevelAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeKind.Level);

    [RelayCommand]
    private Task UpgradeRamAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeKind.Ram);

    [RelayCommand]
    private Task UpgradeCoresAsync(int nodeIndex) => UpgradeAsync(nodeIndex, BotnetUpgradeKind.Cores);

    private async Task UpgradeAsync(int nodeIndex, BotnetUpgradeKind kind)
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
                ? $"Node {nodeIndex + 1} upgraded ({kind}) for ${result.Value!.Cost:N2}."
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
        var view = session.Current.Current.Botnet;
        NodeCount = view.NodeCount;
        TotalEarned = view.TotalEarned;
        ProductionPerSecond = view.ProductionPerSecond;
        NextNodeCost = view.NextNodeCost;
        Nodes = view.Nodes;
    }
}
