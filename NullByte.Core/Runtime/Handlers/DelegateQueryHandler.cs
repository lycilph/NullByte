using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class DelegateQueryHandler<TQuery, TResult>(
    Func<TQuery, IGameContext, TResult> handle) : IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    public TResult Handle(TQuery query, IGameContext context) => handle(query, context);
}
