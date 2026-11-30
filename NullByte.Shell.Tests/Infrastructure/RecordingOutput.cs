using NullByte.Core.Services;

namespace NullByte.Shell.Tests.Infrastructure;

/// <summary>
/// Game output that remembers every line, and lets a test wait for a line that another thread is about to write.
/// </summary>
internal sealed class RecordingOutput : IGameOutput
{
    private readonly List<string> lines = [];
    private readonly List<(string Line, int Count, TaskCompletionSource Signal)> waiters = [];

    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (lines)
                return lines.ToArray();
        }
    }

    public void WriteNarrativeLine(string message) => throw new NotSupportedException();

    public void WriteLine(string message)
    {
        lock (lines)
        {
            lines.Add(message);

            var occurrences = lines.Count(line => line == message);

            foreach (var waiter in waiters.Where(w => w.Line == message && occurrences >= w.Count))
                waiter.Signal.TrySetResult();
        }
    }

    public void WriteLine() => WriteLine(string.Empty);

    /// <summary>
    /// Completes when the line has been written <paramref name="count"/> times (it may already have been),
    /// or fails after the timeout.
    /// </summary>
    public Task WaitForLineAsync(string line, TimeSpan timeout, int count = 1)
    {
        var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        lock (lines)
        {
            if (lines.Count(l => l == line) >= count)
                return Task.CompletedTask;

            waiters.Add((line, count, signal));
        }

        return signal.Task.WaitAsync(timeout);
    }

    public void Clear()
    {
        lock (lines)
        {
            lines.Clear();
        }
    }
}
