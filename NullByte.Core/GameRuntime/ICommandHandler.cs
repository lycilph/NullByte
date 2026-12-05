using NullByte.Domain;

namespace NullByte.Core.GameRuntime;

/// <summary>
/// Applies one command synchronously to the authoritative game state.
/// </summary>
public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    CommandResult<TResult> Handle(
        TCommand command,
        GameState state,
        CommandContext context);
}
