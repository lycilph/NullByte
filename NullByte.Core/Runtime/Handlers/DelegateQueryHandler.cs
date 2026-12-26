using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal sealed class DelegateQueryHandler<TQuery, TResult>(
    Func<TQuery, IGameQueryContext, TResult> handle) : IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    public TResult Handle(TQuery query, IGameQueryContext context) => handle(query, context);
}
