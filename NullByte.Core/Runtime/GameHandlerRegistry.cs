using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class GameHandlerRegistry
{
    private readonly Dictionary<Type, ICommandRegistration> commandRegistrations = [];
    private readonly Dictionary<Type, IQueryRegistration> queryRegistrations = [];
    private readonly SortedDictionary<int, IGameUpdateHandler> updateRegistrations = [];

    public void RegisterCommand<TCommand, TResult>(ICommandHandler<TCommand, TResult> handler)
        where TCommand : ICommand<TResult>
    {
        ArgumentNullException.ThrowIfNull(handler);
        var commandType = typeof(TCommand);
        if (commandRegistrations.ContainsKey(commandType))
        {
            throw new InvalidOperationException(
                $"A command handler is already registered for '{commandType.Name}'.");
        }

        commandRegistrations.Add(commandType, new CommandRegistration<TCommand, TResult>(handler));
    }

    public void RegisterQuery<TQuery, TResult>(IQueryHandler<TQuery, TResult> handler)
        where TQuery : IQuery<TResult>
    {
        ArgumentNullException.ThrowIfNull(handler);
        var queryType = typeof(TQuery);
        if (queryRegistrations.ContainsKey(queryType))
        {
            throw new InvalidOperationException(
                $"A query handler is already registered for '{queryType.Name}'.");
        }

        queryRegistrations.Add(queryType, new QueryRegistration<TQuery, TResult>(handler));
    }

    public void RegisterUpdate(IGameUpdateHandler handler, int order)
    {
        ArgumentNullException.ThrowIfNull(handler);
        if (order < 0)
            throw new ArgumentOutOfRangeException(nameof(order), order, "Update handler order must be non-negative.");
        if (updateRegistrations.ContainsKey(order))
        {
            throw new InvalidOperationException(
                $"An update handler is already registered with order {order}.");
        }

        updateRegistrations.Add(order, handler);
    }

    internal bool TryGetCommand(Type commandType, out ICommandRegistration registration) =>
        commandRegistrations.TryGetValue(commandType, out registration!);

    internal bool TryGetQuery(Type queryType, out IQueryRegistration registration) =>
        queryRegistrations.TryGetValue(queryType, out registration!);

    internal bool HasCommandRegistration(Type commandType) => commandRegistrations.ContainsKey(commandType);

    internal bool HasQueryRegistration(Type queryType) => queryRegistrations.ContainsKey(queryType);

    internal IEnumerable<(int Order, IGameUpdateHandler Handler)> Updates
    {
        get
        {
            foreach (var pair in updateRegistrations)
                yield return (pair.Key, pair.Value);
        }
    }

    internal interface ICommandRegistration
    {
        object Execute(object command, Actor actor, IGameCommandContext context);
    }

    internal interface IQueryRegistration
    {
        object Execute(object query, IGameQueryContext context);
    }

    private sealed class CommandRegistration<TCommand, TResult>(ICommandHandler<TCommand, TResult> handler)
        : ICommandRegistration
        where TCommand : ICommand<TResult>
    {
        public object Execute(object command, Actor actor, IGameCommandContext context) =>
            handler.Handle((TCommand)command, actor, context);
    }

    private sealed class QueryRegistration<TQuery, TResult>(IQueryHandler<TQuery, TResult> handler)
        : IQueryRegistration
        where TQuery : IQuery<TResult>
    {
        public object Execute(object query, IGameQueryContext context) =>
            handler.Handle((TQuery)query, context)!;
    }
}
