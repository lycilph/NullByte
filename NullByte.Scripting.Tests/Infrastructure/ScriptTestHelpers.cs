using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Runtime;
using NullByte.Core.Views;
using NullByte.Scripting;

namespace NullByte.Scripting.Tests.Infrastructure;

internal sealed class ScriptNotificationCollector : IDisposable
{
    private readonly object gate = new();
    private readonly List<ScriptNotification> notifications = [];
    private readonly List<Waiter> waiters = [];
    private readonly IDisposable subscription;

    public ScriptNotificationCollector(ScriptRuntime runtime)
    {
        subscription = runtime.Notifications.Subscribe(Add);
    }

    public IReadOnlyList<ScriptNotification> All
    {
        get
        {
            lock (gate)
                return notifications.ToArray();
        }
    }

    public IReadOnlyList<string> OutputLines
    {
        get
        {
            lock (gate)
            {
                return notifications
                    .OfType<ScriptOutputNotification>()
                    .Select(item => item.Line)
                    .ToArray();
            }
        }
    }

    public Task<T> WaitForAsync<T>(Func<T, bool> predicate, CancellationToken cancellationToken)
        where T : ScriptNotification
    {
        Waiter waiter;
        lock (gate)
        {
            var existing = notifications.OfType<T>().FirstOrDefault(predicate);
            if (existing is not null)
                return Task.FromResult(existing);

            var completion = new TaskCompletionSource<ScriptNotification>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            waiter = new Waiter(
                notification => notification is T typed && predicate(typed),
                completion);
            waiters.Add(waiter);
        }

        return WaitAsync<T>(waiter, cancellationToken);
    }

    public Task<ScriptOutputNotification> WaitForOutputAsync(Func<string, bool> predicate, CancellationToken cancellationToken) =>
        WaitForAsync<ScriptOutputNotification>(
            output => predicate(output.Line),
            cancellationToken);

    public Task<ScriptOutputNotification> WaitForOutputAsync(string line, CancellationToken cancellationToken) =>
        WaitForOutputAsync(candidate => string.Equals(candidate, line, StringComparison.Ordinal), cancellationToken);

    public Task<T> WaitForCountAsync<T>(int count, CancellationToken cancellationToken)
        where T : ScriptNotification
    {
        return WaitForAsync<T>(
            _ =>
            {
                lock (gate)
                    return notifications.OfType<T>().Count() >= count;
            },
            cancellationToken);
    }

    public void Dispose() => subscription.Dispose();

    private async Task<T> WaitAsync<T>(Waiter waiter, CancellationToken cancellationToken)
        where T : ScriptNotification
    {
        try
        {
            var result = await waiter.Completion.Task
                .WaitAsync(ScriptTestHelpers.WaitTimeout, cancellationToken)
                .ConfigureAwait(false);
            return (T)result;
        }
        finally
        {
            lock (gate)
                waiters.Remove(waiter);
        }
    }

    private void Add(ScriptNotification notification)
    {
        WaitersToComplete[] toComplete;
        lock (gate)
        {
            notifications.Add(notification);
            var matched = new List<WaitersToComplete>();
            foreach (var waiter in waiters)
            {
                if (waiter.Matches(notification))
                    matched.Add(new WaitersToComplete(waiter, notification));
            }

            toComplete = matched.ToArray();
        }

        foreach (var item in toComplete)
        {
            lock (gate)
                waiters.Remove(item.Waiter);
            item.Waiter.Completion.TrySetResult(item.Notification);
        }
    }

    private sealed record Waiter(
        Func<ScriptNotification, bool> Matches,
        TaskCompletionSource<ScriptNotification> Completion);

    private sealed record WaitersToComplete(Waiter Waiter, ScriptNotification Notification);
}

internal static class ScriptTestHelpers
{
    // Script compilation and execution continuations use the thread pool. CI runs test
    // projects in parallel on small agents, so keep generous headroom for those waits.
    public static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(60);

    public static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    public static async Task WriteFileAsync(
        IGame game,
        ServerId serverId,
        string path,
        string content,
        CancellationToken cancellationToken)
    {
        var result = await game
            .SendAsync(new WriteServerFileCommand(serverId, path, content), Actor.System, cancellationToken)
            .ConfigureAwait(false);
        Assert.True(result.IsSuccess, result.Message);
    }

    public static async Task ScanAsync(IGame game, CancellationToken cancellationToken)
    {
        var result = await game.SendAsync(new ScanCommand(), Actor.System, cancellationToken).ConfigureAwait(false);
        Assert.True(result.IsSuccess, result.Message);
    }

    public static async Task EarnMoneyAsync(IGame game, decimal amount, CancellationToken cancellationToken)
    {
        var result = await game
            .SendAsync(new EarnMoneyCommand(amount), Actor.System, cancellationToken)
            .ConfigureAwait(false);
        Assert.True(result.IsSuccess, result.Message);
    }

    public static Task FlushAsync(IGame game, CancellationToken cancellationToken) =>
        game.QueryAsync(new GetPlayerProfileQuery(), cancellationToken);

    public static async Task AdvanceAsync(
        IGame game,
        FakeTimeProvider time,
        TimeSpan duration,
        CancellationToken cancellationToken)
    {
        time.Advance(duration);
        await FlushAsync(game, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<OperationView> WaitForScriptOperationAsync(
        IGame game,
        int pid,
        CancellationToken cancellationToken)
    {
        var owner = Actor.Script($"process-{pid}");
        await WaitUntilAsync(
            () => game.Current.Operations.Active.Any(operation => operation.Owner == owner),
            cancellationToken,
            $"script process {pid} operation").ConfigureAwait(false);
        return game.Current.Operations.Active.Single(operation => operation.Owner == owner);
    }

    public static async Task WaitUntilAsync(
        Func<bool> condition,
        CancellationToken cancellationToken,
        string description = "condition")
    {
        var deadline = TimeProvider.System.GetTimestamp();
        var limit = WaitTimeout.Ticks;
        while (!condition())
        {
            if (TimeProvider.System.GetElapsedTime(deadline) > TimeSpan.FromTicks(limit))
                Assert.Fail($"Timed out waiting for {description}.");
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task WaitUntilAsync(
        Func<Task<bool>> condition,
        CancellationToken cancellationToken,
        string description = "condition")
    {
        var deadline = TimeProvider.System.GetTimestamp();
        var limit = WaitTimeout.Ticks;
        while (!await condition().ConfigureAwait(false))
        {
            if (TimeProvider.System.GetElapsedTime(deadline) > TimeSpan.FromTicks(limit))
                Assert.Fail($"Timed out waiting for {description}.");
            await Task.Delay(5, cancellationToken).ConfigureAwait(false);
        }
    }
}
