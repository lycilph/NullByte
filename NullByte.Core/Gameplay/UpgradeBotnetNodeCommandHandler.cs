using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Gameplay;

namespace NullByte.Core.Gameplay;

public sealed class UpgradeBotnetNodeCommandHandler(BotnetFormulas formulas)
    : ICommandHandler<UpgradeBotnetNodeCommand, BotnetPurchaseResult>
{
    public CommandResult<BotnetPurchaseResult> Handle(
        UpgradeBotnetNodeCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.NodeIndex < 0 || command.NodeIndex >= state.Botnet.NodeCount)
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-node-not-found", "There is no such botnet node.");

        if (!Enum.IsDefined(command.UpgradeType))
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-upgrade-invalid", "That upgrade type is not supported.");

        var upgradeKind = command.UpgradeType switch
        {
            BotnetUpgradeType.Level => NullByte.Domain.Botnet.BotnetUpgradeKind.Level,
            BotnetUpgradeType.Ram => NullByte.Domain.Botnet.BotnetUpgradeKind.Ram,
            BotnetUpgradeType.Cores => NullByte.Domain.Botnet.BotnetUpgradeKind.Cores,
            _ => (NullByte.Domain.Botnet.BotnetUpgradeKind?)null
        };
        if (upgradeKind is null)
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-upgrade-invalid", "That upgrade type is not supported.");

        var node = state.Botnet.Nodes[command.NodeIndex];
        var rawCost = formulas.CalculateUpgradeCost(node, upgradeKind.Value);
        if (rawCost is null)
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-upgrade-maxed", "That upgrade is already at its maximum.");

        decimal cost;
        try { cost = checked((decimal)rawCost.Value); }
        catch (OverflowException)
        {
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-cost-out-of-range", "That upgrade cost exceeds the supported money range.");
        }

        if (!double.IsFinite(rawCost.Value) || rawCost.Value < 0)
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-cost-out-of-range", "That upgrade cost is invalid.");
        if (!state.Player.TrySubtractMoney(cost))
            return CommandResult<BotnetPurchaseResult>.Rejected("insufficient-funds", $"Not enough money. That upgrade costs ${cost:N2}.");

        state.Botnet.UpgradeNode(command.NodeIndex, upgradeKind.Value);
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(true, null, cost, command.NodeIndex));
    }
}
