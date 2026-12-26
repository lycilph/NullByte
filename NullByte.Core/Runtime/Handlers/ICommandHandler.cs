using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal interface ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    CommandResult<TResult> Handle(TCommand command, Actor actor, IGameCommandContext context);
}
