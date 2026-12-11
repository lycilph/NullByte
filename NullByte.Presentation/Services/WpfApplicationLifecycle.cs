using NullByte.Core.Lifecycle;
using System.Windows;

namespace NullByte.Presentation.Services;

public sealed class WpfApplicationLifetime : IApplicationLifetime
{
    public void RequestShutdown()
    {
        var application = Application.Current;
        if (application is null)
            return;

        application.Dispatcher.BeginInvoke(
            new Action(() => application.MainWindow?.Close()));
    }
}