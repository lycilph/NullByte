using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Commands;

/// <summary>
/// Applies one command synchronously to the authoritative game state.
/// </summary>
public interface ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    CommandResult<TResult> Handle(
        TCommand command,
        GameState state,
        CommandContext context);
}
