using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptBotnetApiAdapter(ScriptApiAdapter core) : IScriptBotnetApi
{
    public async Task<int> NumberOfNodesAsync() =>
        (await GetBotnetAsync().ConfigureAwait(false)).Nodes.Length;

    public async Task<ScriptBotnetActionResult> PurchaseNodeAsync() =>
        await PurchaseAsync(
            new PurchaseBotnetNodeCommand(),
            "The botnet purchase could not be completed.").ConfigureAwait(false);

    public async Task<ScriptBotnetNodeInfo> GetNodeStatsAsync(int nodeIndex)
    {
        var state = await GetBotnetAsync().ConfigureAwait(false);
        var node = state.Nodes.FirstOrDefault(item => item.Index == nodeIndex)
            ?? throw new ScriptApiException("index-out-of-range", $"There is no botnet node at index {nodeIndex}.");
        return new ScriptBotnetNodeInfo(node.Level, node.Ram, node.Cores, node.ProductionPerSecond);
    }

    public async Task<decimal?> GetNextNodeCostAsync() =>
        (await GetBotnetAsync().ConfigureAwait(false)).NextNodeCost;

    public async Task<decimal?> GetLevelUpgradeCostAsync(int nodeIndex) =>
        (await FindNodeAsync(nodeIndex).ConfigureAwait(false))?.LevelUpgradeCost;

    public async Task<decimal?> GetRamUpgradeCostAsync(int nodeIndex) =>
        (await FindNodeAsync(nodeIndex).ConfigureAwait(false))?.RamUpgradeCost;

    public async Task<decimal?> GetCoreUpgradeCostAsync(int nodeIndex) =>
        (await FindNodeAsync(nodeIndex).ConfigureAwait(false))?.CoresUpgradeCost;

    public Task<ScriptBotnetActionResult> UpgradeLevelAsync(int nodeIndex) =>
        PurchaseAsync(
            new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Level),
            "The botnet upgrade could not be completed.");

    public Task<ScriptBotnetActionResult> UpgradeRamAsync(int nodeIndex) =>
        PurchaseAsync(
            new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Ram),
            "The botnet upgrade could not be completed.");

    public Task<ScriptBotnetActionResult> UpgradeCoreAsync(int nodeIndex) =>
        PurchaseAsync(
            new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Cores),
            "The botnet upgrade could not be completed.");

    private async Task<BotnetDetailsQueryResult> GetBotnetAsync()
    {
        core.RequireCapability(UnlockIds.BotnetInspect);
        var state = await core.Game
            .QueryAsync(new GetBotnetQuery(), core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return state;
    }

    private async Task<BotnetNodeQueryResult?> FindNodeAsync(int nodeIndex)
    {
        var state = await GetBotnetAsync().ConfigureAwait(false);
        return state.Nodes.FirstOrDefault(item => item.Index == nodeIndex);
    }

    private async Task<ScriptBotnetActionResult> PurchaseAsync(
        ICommand<BotnetPurchaseResult> command,
        string failureMessage)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        var result = await core.Game
            .SendAsync(command, core.Actor, core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        if (result.IsSuccess && result.Value is not null)
            return new ScriptBotnetActionResult(true, null, result.Value.Cost, result.Value.NodeIndex);

        return new ScriptBotnetActionResult(
            false,
            result.Message ?? failureMessage,
            0m,
            -1,
            result.RejectionCode ?? "botnet-rejected");
    }
}
