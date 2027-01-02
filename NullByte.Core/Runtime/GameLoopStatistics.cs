namespace NullByte.Core.Runtime;

/// <summary>Derived figures for a chronological series of <see cref="GameLoopSample"/>.</summary>
public static class GameLoopStatistics
{
    private const double OutlierFactor = 3;
    private const double OutlierFloorMilliseconds = 2;

    /// <summary>For each sample, the mean work in milliseconds over the window ending at it.</summary>
    public static double[] MovingAverage(IReadOnlyList<GameLoopSample> samples, TimeSpan window)
    {
        var averages = new double[samples.Count];
        var start = 0;
        var sum = 0d;
        for (var index = 0; index < samples.Count; index++)
        {
            sum += samples[index].Work.TotalMilliseconds;
            while (samples[index].At - samples[start].At >= window && start < index)
                sum -= samples[start++].Work.TotalMilliseconds;
            averages[index] = sum / (index - start + 1);
        }

        return averages;
    }

    /// <summary>
    /// A tick is an outlier when it is well above its moving average. The floor keeps
    /// sub-millisecond jitter from counting.
    /// </summary>
    public static bool IsOutlier(GameLoopSample sample, double average) =>
        sample.Work.TotalMilliseconds > Math.Max(average * OutlierFactor, OutlierFloorMilliseconds);
}
