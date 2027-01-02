namespace NullByte.Core.Runtime;

/// <summary>One loop iteration that advanced the simulation.</summary>
/// <param name="At">Time since the monitor was created.</param>
/// <param name="Work">Busy time since the previous sample, excluding waits.</param>
/// <param name="Budget">Real time available for the steps covered by this sample.</param>
/// <param name="Steps">Fixed steps run.</param>
/// <param name="Dropped">Simulation time discarded at the catch-up limit.</param>
public readonly record struct GameLoopSample(
    TimeSpan At,
    TimeSpan Work,
    TimeSpan Budget,
    int Steps,
    TimeSpan Dropped);

/// <summary>
/// Bounded, thread-safe buffer of loop timings. The game loop writes and diagnostics read.
/// Disabled by default; enabling starts a new recording and disabling keeps the last one.
/// </summary>
public sealed class GameLoopMonitor(TimeProvider timeProvider, int capacity = 4096)
{
    private readonly Queue<GameLoopSample> samples = new(capacity);
    private readonly Lock gate = new();
    private readonly long origin = timeProvider.GetTimestamp();
    private volatile bool enabled;

    public GameLoopMonitor()
        : this(TimeProvider.System)
    {
    }

    public bool IsEnabled
    {
        get => enabled;
        set
        {
            lock (gate)
            {
                if (value && !enabled)
                    samples.Clear();
                enabled = value;
            }
        }
    }

    /// <summary>The current time on the same axis as <see cref="GameLoopSample.At"/>.</summary>
    public TimeSpan Now => timeProvider.GetElapsedTime(origin);

    public void Record(TimeSpan work, TimeSpan budget, int steps, TimeSpan dropped)
    {
        lock (gate)
        {
            if (!enabled)
                return;

            if (samples.Count == capacity)
                samples.Dequeue();
            samples.Enqueue(new GameLoopSample(Now, work, budget, steps, dropped));
        }
    }

    public GameLoopSample[] Snapshot()
    {
        lock (gate)
            return [.. samples];
    }
}
