using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Economy;

namespace NullByte.Core.Runtime;

internal sealed partial class GameEngine
{
    private CommandResult<decimal> Handle(EarnMoneyCommand command, Actor actor)
    {
        if (command.Amount <= 0m)
            return CommandResult<decimal>.Rejected("invalid-amount", "The earned amount must be positive.");
        if (command.Amount > decimal.MaxValue - state.Player.Money)
            return CommandResult<decimal>.Rejected("money-overflow", "The amount would exceed the maximum supported balance.");

        state.Player.Money += command.Amount;
        Emit(new MoneyEarned(command.Amount, state.Player.Money, command.Reason, actor));
        return CommandResult<decimal>.Success(state.Player.Money);
    }

    private decimal Handle(GetMoneyQuery query) => state.Player.Money;
}
