using NullByte.Domain;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Facts;

namespace NullByte.Core.Gameplay.Botnet;

public sealed class PurchaseBotnetNodeCommandHandler(BotnetFormulas formulas)
    : ICommandHandler<PurchaseBotnetNodeCommand, BotnetPurchaseResult>
{
    public CommandResult<BotnetPurchaseResult> Handle(
        PurchaseBotnetNodeCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        var rawCost = formulas.CalculateNodePurchaseCost(state.Botnet.NodeCount);
        if (!TryConvertCost(rawCost, out var cost))
            return CommandResult<BotnetPurchaseResult>.Rejected("botnet-cost-out-of-range", "The next node cost exceeds the supported money range.");
        if (!state.Player.TrySubtractMoney(cost))
            return CommandResult<BotnetPurchaseResult>.Rejected("insufficient-funds", $"Not enough money. A new node costs ${cost:N2}.");

        var nodeIndex = state.Botnet.NodeCount;
        state.Botnet.AddNode();
        context.PublishFact(new BotnetNodePurchasedFact(nodeIndex, cost));
        return CommandResult<BotnetPurchaseResult>.Success(new BotnetPurchaseResult(true, null, cost, nodeIndex));
    }

    private static bool TryConvertCost(double value, out decimal cost)
    {
        try { cost = checked((decimal)value); return value >= 0 && double.IsFinite(value); }
        catch (OverflowException) { cost = 0; return false; }
    }
}
