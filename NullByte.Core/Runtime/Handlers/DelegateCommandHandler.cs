using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class DelegateCommandHandler<TCommand, TResult>(
    Func<TCommand, Actor, IGameCommandContext, CommandResult<TResult>> handle) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    public CommandResult<TResult> Handle(TCommand command, Actor actor, IGameCommandContext context) =>
        handle(command, actor, context);
}
