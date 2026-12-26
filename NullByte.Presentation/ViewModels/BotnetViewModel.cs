using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Views;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Projection;
using System.Globalization;

namespace NullByte.Presentation.ViewModels;

public sealed record BotnetNodeRow(
    int Index,
    string Summary,
    string LevelAction,
    string RamAction,
    string CoresAction,
    bool CanUpgradeLevel,
    bool CanUpgradeRam,
    bool CanUpgradeCores);

public sealed partial class BotnetViewModel : ObservableObject, IDisposable
{
    private readonly IGame game;
    private readonly ViewProjection projection;
    private (int Nodes, int Upgrades, double Production) shape;
    private bool isActive;
    private int refreshVersion;

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PurchaseAction { get; set; } = "Buy node";

    [ObservableProperty]
    public partial IReadOnlyList<BotnetNodeRow> Nodes { get; set; } = [];

    [ObservableProperty]
    public partial string Status { get; set; } = string.Empty;

    public BotnetViewModel(IGame game, IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.game = game;
        projection = ViewProjection.Bind(game, dispatcher, static view => view.Botnet, Apply);
    }

    /// <summary>Node details are only queried while the page is shown.</summary>
    public Task ActivateAsync()
    {
        isActive = true;
        return RefreshAsync();
    }

    public void Deactivate() => isActive = false;

    public void Dispose() => projection.Dispose();

    [RelayCommand]
    private Task PurchaseNodeAsync() => SendAsync(new PurchaseBotnetNodeCommand());

    [RelayCommand]
    private Task UpgradeLevelAsync(int index) =>
        SendAsync(new UpgradeBotnetNodeCommand(index, BotnetUpgradeKind.Level));

    [RelayCommand]
    private Task UpgradeRamAsync(int index) =>
        SendAsync(new UpgradeBotnetNodeCommand(index, BotnetUpgradeKind.Ram));

    [RelayCommand]
    private Task UpgradeCoresAsync(int index) =>
        SendAsync(new UpgradeBotnetNodeCommand(index, BotnetUpgradeKind.Cores));

    private void Apply(BotnetView? botnet)
    {
        if (botnet is null)
            return;

        Summary = string.Create(
            CultureInfo.InvariantCulture,
            $"{botnet.NodeCount} nodes · ${botnet.ProductionPerSecond:N2}/s · ${botnet.TotalEarned:N2} earned");

        var next = (botnet.NodeCount, botnet.UpgradeCount, botnet.ProductionPerSecond);
        if (next == shape)
            return;

        shape = next;
        // isActive is false while Bind runs, so projection is assigned before any refresh.
        if (isActive)
            _ = RefreshAsync();
    }

    private async Task SendAsync(ICommand<BotnetPurchaseResult> command)
    {
        Status = string.Empty;
        try
        {
            var result = await game.SendAsync(command, Actor.Ui);
            if (!result.IsSuccess)
                projection.TryPost(() => Status = result.Message ?? "Purchase failed.");
            else
                await RefreshAsync();
        }
        catch (Exception exception)
        {
            projection.TryPost(() => Status = exception.Message);
        }
    }

    private async Task RefreshAsync()
    {
        var version = Interlocked.Increment(ref refreshVersion);
        try
        {
            var details = await game.QueryAsync(new GetBotnetQuery()).ConfigureAwait(false);
            projection.TryPost(() =>
            {
                if (version != Volatile.Read(ref refreshVersion))
                    return;

                PurchaseAction = $"Buy node ({Cost(details.NextNodeCost)})";
                Nodes = details.Nodes.Select(node => new BotnetNodeRow(
                    node.Index,
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"Node {node.Index} · level {node.Level} · ram {node.Ram} · cores {node.Cores} · ${node.ProductionPerSecond:N2}/s"),
                    $"Level ({Cost(node.LevelUpgradeCost)})",
                    $"RAM ({Cost(node.RamUpgradeCost)})",
                    $"Cores ({Cost(node.CoresUpgradeCost)})",
                    node.LevelUpgradeCost is not null,
                    node.RamUpgradeCost is not null,
                    node.CoresUpgradeCost is not null)).ToArray();
            });
        }
        catch (Exception exception)
        {
            projection.TryPost(() => Status = exception.Message);
        }
    }

    private static string Cost(decimal? cost) =>
        cost is { } value ? string.Create(CultureInfo.InvariantCulture, $"${value:N2}") : "max";
}
