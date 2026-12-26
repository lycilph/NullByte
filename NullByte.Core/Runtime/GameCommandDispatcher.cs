using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class GameCommandDispatcher(GameHandlerRegistry registry)
{
    public CommandResult<TResult> ExecuteCommand<TResult>(
        ICommand<TResult> command,
        Actor actor,
        IGameCommandContext context)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(context);
        if (!registry.TryGetCommand(command.GetType(), out var registration))
        {
            return CommandResult<TResult>.Failed(
                $"No handler is registered for command '{command.GetType().Name}'.");
        }

        return (CommandResult<TResult>)registration.Execute(command, actor, context);
    }

    public TResult ExecuteQuery<TResult>(IQuery<TResult> query, IGameQueryContext context)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(context);
        if (!registry.TryGetQuery(query.GetType(), out var registration))
        {
            throw new NotSupportedException(
                $"No handler is registered for query '{query.GetType().Name}'.");
        }

        return (TResult)registration.Execute(query, context);
    }
}
