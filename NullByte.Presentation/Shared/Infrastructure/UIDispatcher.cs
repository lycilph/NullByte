using System.Windows.Threading;

namespace NullByte.Presentation.Shared.Infrastructure;

public sealed class UIDispatcher : IDispatcher
{
    private readonly Dispatcher dispatcher;

    public UIDispatcher(Dispatcher dispatcher)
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
