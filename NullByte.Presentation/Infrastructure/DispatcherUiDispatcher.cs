using System.Windows.Threading;

namespace NullByte.Presentation.Infrastructure;

public sealed class DispatcherUiDispatcher : IUiDispatcher
{
    private readonly Dispatcher dispatcher;

    public DispatcherUiDispatcher(Dispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        this.dispatcher = dispatcher;
    }

    public void Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        dispatcher.BeginInvoke(DispatcherPriority.Normal, action);
    }
}
