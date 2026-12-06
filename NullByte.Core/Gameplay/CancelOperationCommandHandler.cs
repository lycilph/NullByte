using NullByte.Core.GameRuntime;
using NullByte.Domain;

namespace NullByte.Core.Gameplay;

public sealed class CancelOperationCommandHandler : ICommandHandler<CancelOperationCommand, bool>
{
    public CommandResult<bool> Handle(
        CancelOperationCommand command,
        GameState state,
        CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);

        return context.CancelOperation(command.OperationId)
            ? CommandResult<bool>.Success(true)
            : CommandResult<bool>.Rejected(
                "operation-not-found-or-not-owned",
                "The operation is no longer active or is owned by another actor.");
    }
}
