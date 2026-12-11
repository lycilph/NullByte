using NullByte.Domain;

namespace NullByte.Core.Gameplay;

public sealed class AddPlayerMoneyCommandHandler
    : ICommandHandler<AddPlayerMoneyCommand, AddPlayerMoneyResult>
{
    public CommandResult<AddPlayerMoneyResult> Handle(
        AddPlayerMoneyCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(context);

        if (command.Amount <= 0)
            return CommandResult<AddPlayerMoneyResult>.Rejected("money-amount-invalid", "The amount must be greater than zero.");
        if (command.Amount > decimal.MaxValue - state.Player.Money)
            return CommandResult<AddPlayerMoneyResult>.Rejected("money-overflow", "The amount would exceed the maximum supported balance.");

        state.Player.AddMoney(command.Amount);
        return CommandResult<AddPlayerMoneyResult>.Success(new AddPlayerMoneyResult(command.Amount, state.Player.Money));
    }
}
