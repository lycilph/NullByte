using NullByte.Presentation.Infrastructure;

namespace NullByte.Presentation.Tests.Infrastructure;

public sealed class InlineUiDispatcher : IUiDispatcher
{
    public void Post(Action action) => action();
}
