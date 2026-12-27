using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class DelegateCommandHandler<TCommand, TResult>(
    Func<TCommand, Actor, IGameContext, CommandResult<TResult>> handle) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    public CommandResult<TResult> Handle(TCommand command, Actor actor, IGameContext context) =>
        handle(command, actor, context);
}
