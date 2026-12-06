using NullByte.Core.GameRuntime;
using NullByte.Domain;

namespace NullByte.Core.Gameplay;

public sealed class CancelOwnedOperationsCommandHandler
    : ICommandHandler<CancelOwnedOperationsCommand, int>
{
    public CommandResult<int> Handle(
        CancelOwnedOperationsCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        return CommandResult<int>.Success(context.CancelOwnedOperations());
    }
}
