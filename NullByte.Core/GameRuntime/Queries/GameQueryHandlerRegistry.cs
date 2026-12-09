using NullByte.Domain;

namespace NullByte.Core.GameRuntime.Queries;

/// <summary>
/// Holds the typed query handlers for one game runtime.
/// Register handlers before the runtime starts accepting work.
/// </summary>
public sealed class GameQueryHandlerRegistry
{
    private readonly Dictionary<Type, object> handlers = [];
    private bool isSealed;

    public void Register<TQuery, TResult>(IGameQueryHandler<TQuery, TResult> handler)
        where TQuery : IGameQuery<TResult>
    {
        ArgumentNullException.ThrowIfNull(handler);

        if (isSealed)
            throw new InvalidOperationException("The query handler registry is already in use.");

        if (!handlers.TryAdd(typeof(TQuery), new QueryHandlerInvoker<TQuery, TResult>(handler)))
            throw new InvalidOperationException($"A handler for query '{typeof(TQuery).Name}' is already registered.");
    }

    internal TResult Handle<TResult>(IGameQuery<TResult> query, GameState state)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(state);

        if (!handlers.TryGetValue(query.GetType(), out var invoker))
            throw new InvalidOperationException(
                $"No handler is registered for query '{query.GetType().Name}'.");

        return ((IGameQueryHandlerInvoker<TResult>)invoker).Handle(query, state);
    }

    internal void Seal() => isSealed = true;

    private interface IGameQueryHandlerInvoker<TResult>
    {
        TResult Handle(IGameQuery<TResult> query, GameState state);
    }

    private sealed class QueryHandlerInvoker<TQuery, TResult>(
        IGameQueryHandler<TQuery, TResult> handler) : IGameQueryHandlerInvoker<TResult>
        where TQuery : IGameQuery<TResult>
    {
        public TResult Handle(IGameQuery<TResult> query, GameState state) =>
            handler.Handle((TQuery)query, state);
    }
}
