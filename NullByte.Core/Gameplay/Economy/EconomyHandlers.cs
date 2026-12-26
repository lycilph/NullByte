using NullByte.Core.Contracts;
using NullByte.Core.Runtime;

namespace NullByte.Core.Gameplay.Economy;

internal static class EconomyHandlers
{
    public static CommandResult<decimal> Handle(
        EarnMoneyCommand command,
        Actor actor,
        IGameCommandContext context)
    {
        if (command.Amount <= 0m)
            return CommandResult<decimal>.Rejected("invalid-amount", "The earned amount must be positive.");
        if (command.Amount > decimal.MaxValue - context.Player.Money)
        {
            return CommandResult<decimal>.Rejected(
                "money-overflow",
                "The amount would exceed the maximum supported balance.");
        }

        context.Player.Money += command.Amount;
        context.Emit(new MoneyEarned(command.Amount, context.Player.Money, command.Reason, actor));
        return CommandResult<decimal>.Success(context.Player.Money);
    }

    public static decimal Handle(GetMoneyQuery query, IGameQueryContext context) => context.Player.Money;
}
