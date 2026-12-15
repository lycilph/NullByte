using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptBotnetApiAdapter(ScriptApiAdapter core) : IScriptBotnetApi
{
    public async Task<int> NumberOfNodesAsync() =>
        (await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false)).NodeCount;

    public async Task<ScriptBotnetPurchaseResult> PurchaseNodeAsync()
    {
        try
        {
            var result = await core.SubmitAsync(new PurchaseBotnetNodeCommand(), "The botnet purchase could not be completed.").ConfigureAwait(false);
            return Map(result);
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptBotnetNodeInfo> GetNodeStatsAsync(int nodeIndex)
    {
        var node = await GetNodeAsync(nodeIndex).ConfigureAwait(false);
        return new ScriptBotnetNodeInfo(node.Level, node.Ram, node.Cores, node.ProductionPerSecond);
    }

    public async Task<decimal?> GetNextNodeCostAsync()
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        // The query uses decimal.MaxValue as its out-of-range sentinel.
        return state.NextNodeCost == decimal.MaxValue ? null : state.NextNodeCost;
    }

    public async Task<decimal?> GetLevelUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.LevelUpgradeCost;

    public async Task<decimal?> GetRamUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.RamUpgradeCost;

    public async Task<decimal?> GetCoreUpgradeCostAsync(int nodeIndex) =>
        (await TryGetNodeAsync(nodeIndex).ConfigureAwait(false))?.CoresUpgradeCost;

    public Task<ScriptBotnetPurchaseResult> UpgradeLevelAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Level);

    public Task<ScriptBotnetPurchaseResult> UpgradeRamAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Ram);

    public Task<ScriptBotnetPurchaseResult> UpgradeCoreAsync(int nodeIndex) =>
        UpgradeAsync(nodeIndex, BotnetUpgradeType.Cores);

    private async Task<ScriptBotnetPurchaseResult> UpgradeAsync(int nodeIndex, BotnetUpgradeType upgradeType)
    {
        try
        {
            var result = await core.SubmitAsync(
                new UpgradeBotnetNodeCommand(nodeIndex, upgradeType),
                "The botnet upgrade could not be completed.").ConfigureAwait(false);
            return Map(result);
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    private async Task<BotnetNodeView> GetNodeAsync(int nodeIndex)
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        return state.Nodes.FirstOrDefault(node => node.Index == nodeIndex)
            ?? throw new ScriptApiException("index-out-of-range", $"There is no botnet node at index {nodeIndex}.");
    }

    private async Task<BotnetNodeView?> TryGetNodeAsync(int nodeIndex)
    {
        var state = await core.QueryAsync(new GetBotnetStateQuery()).ConfigureAwait(false);
        return state.Nodes.FirstOrDefault(node => node.Index == nodeIndex);
    }

    private static ScriptBotnetPurchaseResult Map(BotnetPurchaseResult result) =>
        new(result.Succeeded, result.FailureMessage, result.Cost, result.NodeIndex);

    private static ScriptBotnetPurchaseResult Failed(string message, string code) =>
        new(false, message, 0m, -1, code);
}
