using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class ImmediateDispatcher : IDispatcher
{
    public void Post(Action action) => action();
}
