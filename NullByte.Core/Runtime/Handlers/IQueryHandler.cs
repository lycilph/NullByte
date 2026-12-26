using NullByte.Core.Contracts;

namespace NullByte.Core.Runtime;

internal interface IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    TResult Handle(TQuery query, IGameQueryContext context);
}
