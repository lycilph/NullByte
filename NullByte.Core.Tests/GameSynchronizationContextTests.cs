using NullByte.Core.Threading;

namespace NullByte.Core.Tests;

public sealed class GameSynchronizationContextTests
{
    [Fact]
    public void DrainBatch_ProcessesOnlyCallbacksQueuedAtBatchStart()
    {
        var context = new GameSynchronizationContext();
        var previous = SynchronizationContext.Current;
        var calls = new List<int>();

        try
        {
            context.BindToCurrentThread();
            context.Post(_ =>
            {
                calls.Add(1);
                context.Post(_ => calls.Add(2), null);
            }, null);

            Assert.Equal(1, context.DrainBatch());
            Assert.Equal(new[] { 1 }, calls);
            Assert.Equal(1, context.DrainBatch());
            Assert.Equal(new[] { 1, 2 }, calls);
        }
        finally
        {
            context.Complete();
            context.Release();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void Post_FromAnotherThread_IsDrainedOnBoundThread()
    {
        var context = new GameSynchronizationContext();
        var previous = SynchronizationContext.Current;
        var gameThreadId = Environment.CurrentManagedThreadId;
        var callbackThreadId = 0;

        try
        {
            context.BindToCurrentThread();
            var worker = new Thread(() => context.Post(_ => callbackThreadId = Environment.CurrentManagedThreadId, null));
            worker.Start();
            worker.Join();

            Assert.Equal(1, context.DrainBatch());
            Assert.Equal(gameThreadId, callbackThreadId);
        }
        finally
        {
            context.Complete();
            context.Release();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void DrainBatch_WhenCallbackThrows_ContinuesAndAggregatesExceptions()
    {
        var context = new GameSynchronizationContext();
        var previous = SynchronizationContext.Current;
        var laterCallbackRan = false;

        try
        {
            context.BindToCurrentThread();
            context.Post(_ => throw new InvalidOperationException("Expected failure."), null);
            context.Post(_ => laterCallbackRan = true, null);

            var exception = Assert.Throws<AggregateException>(() => context.DrainBatch());

            Assert.Single(exception.InnerExceptions);
            Assert.True(laterCallbackRan);
        }
        finally
        {
            context.Complete();
            context.Release();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void Complete_RejectsNewWorkAndDiscardsPendingCallbacks()
    {
        var context = new GameSynchronizationContext();
        var previous = SynchronizationContext.Current;

        try
        {
            context.BindToCurrentThread();
            context.Post(_ => { }, null);
            context.Complete();

            Assert.Equal(0, context.PendingCount);
            Assert.Throws<InvalidOperationException>(() => context.Post(_ => { }, null));
        }
        finally
        {
            context.Release();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void VerifyAccess_FromAnotherThread_ThrowsInvalidOperationException()
    {
        var context = new GameSynchronizationContext();
        var previous = SynchronizationContext.Current;

        try
        {
            context.BindToCurrentThread();
            Exception? workerException = null;
            var worker = new Thread(() =>
            {
                try
                {
                    context.VerifyAccess();
                }
                catch (Exception exception)
                {
                    workerException = exception;
                }
            });
            worker.Start();
            worker.Join();

            Assert.IsType<InvalidOperationException>(workerException);
        }
        finally
        {
            context.Complete();
            context.Release();
            SynchronizationContext.SetSynchronizationContext(previous);
        }
    }

    [Fact]
    public void Send_IsNotSupported()
    {
        var context = new GameSynchronizationContext();

        Assert.Throws<NotSupportedException>(() => context.Send(_ => { }, null));
    }
}
