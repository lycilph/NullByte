using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Botnet;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptBotnetApiAdapter(IGame game, Actor actor, CancellationToken cancellationToken)
    : IScriptBotnetApi
{
    public async Task<ScriptBotnetInfo> GetStateAsync()
    {
        var view = game.Current;
        if (view.Mode != ProgressionMode.Freeplay &&
            !view.Unlocks.Unlocked.Contains(UnlockIds.BotnetInspect, StringComparer.Ordinal))
        {
            throw new ScriptApiException(
                "unlock-required",
                $"This action requires the '{UnlockIds.BotnetInspect}' capability, which is not available yet.");
        }

        var botnet = await game.QueryAsync(new GetBotnetQuery(), cancellationToken).ConfigureAwait(false);
        return new ScriptBotnetInfo(
            botnet.ProductionPerSecond,
            botnet.TotalEarned,
            botnet.NextNodeCost,
            botnet.Nodes.Select(node => new ScriptBotnetNode(
                node.Index,
                node.Level,
                node.Ram,
                node.Cores,
                node.ProductionPerSecond,
                node.LevelUpgradeCost,
                node.RamUpgradeCost,
                node.CoresUpgradeCost)).ToArray());
    }

    public Task<ScriptBotnetPurchase> PurchaseNodeAsync() => SendAsync(new PurchaseBotnetNodeCommand());

    public Task<ScriptBotnetPurchase> UpgradeLevelAsync(int nodeIndex) =>
        SendAsync(new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Level));

    public Task<ScriptBotnetPurchase> UpgradeRamAsync(int nodeIndex) =>
        SendAsync(new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Ram));

    public Task<ScriptBotnetPurchase> UpgradeCoresAsync(int nodeIndex) =>
        SendAsync(new UpgradeBotnetNodeCommand(nodeIndex, BotnetUpgradeKind.Cores));

    private async Task<ScriptBotnetPurchase> SendAsync(ICommand<BotnetPurchaseResult> command)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await game.SendAsync(command, actor, cancellationToken).ConfigureAwait(false);
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "botnet-rejected",
                result.Message ?? "Botnet command was rejected.");
        }

        return new ScriptBotnetPurchase(result.Value!.NodeIndex, result.Value.Cost);
    }
}
