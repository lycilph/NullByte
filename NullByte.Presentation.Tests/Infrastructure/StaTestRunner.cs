using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Windows.Threading;

namespace NullByte.Presentation.Tests.Infrastructure;

public static class StaTestRunner
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(2);

    // WPF can deadlock when parallel test threads load shared XAML resources concurrently.
    private static readonly Lock Gate = new();

    public static void Run(Action action, [CallerMemberName] string testName = "")
    {
        ArgumentNullException.ThrowIfNull(action);
        Run<object?>(() =>
        {
            action();
            return null;
        }, testName);
    }

    public static T Run<T>(Func<T> action, [CallerMemberName] string testName = "")
    {
        ArgumentNullException.ThrowIfNull(action);

        lock (Gate)
        {
            T? result = default;
            Exception? failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    result = action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    var dispatcher = Dispatcher.FromThread(Thread.CurrentThread);
                    if (dispatcher is not null && !dispatcher.HasShutdownStarted)
                        dispatcher.InvokeShutdown();
                }
            })
            {
                IsBackground = true,
                Name = $"STA test: {testName}"
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            if (!thread.Join(DefaultTimeout))
            {
                throw new TimeoutException(
                    $"STA test '{testName}' did not complete within {DefaultTimeout}. " +
                    "The test may be blocked waiting for WPF dispatcher work.");
            }

            if (failure is not null)
                ExceptionDispatchInfo.Capture(failure).Throw();

            return result!;
        }
    }
}
