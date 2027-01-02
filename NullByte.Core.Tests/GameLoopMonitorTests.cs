using NullByte.Core.Runtime;

namespace NullByte.Core.Tests;

public sealed class GameLoopMonitorTests
{
    [Fact]
    public void Record_Disabled_StoresNothing()
    {
        var monitor = new GameLoopMonitor();

        Record(monitor, 1);

        Assert.Empty(monitor.Snapshot());
    }

    [Fact]
    public void Record_OverCapacity_DropsOldestSample()
    {
        var monitor = new GameLoopMonitor(TimeProvider.System, 2) { IsEnabled = true };

        Record(monitor, 1);
        Record(monitor, 2);
        Record(monitor, 3);

        double[] expected = [2, 3];
        Assert.Equal(expected, monitor.Snapshot().Select(sample => sample.Work.TotalMilliseconds));
    }

    [Fact]
    public void IsEnabled_Reenabled_StartsNewRecording()
    {
        var monitor = new GameLoopMonitor { IsEnabled = true };
        Record(monitor, 1);

        monitor.IsEnabled = false;
        Assert.Single(monitor.Snapshot());
        monitor.IsEnabled = true;

        Assert.Empty(monitor.Snapshot());
    }

    [Fact]
    public void MovingAverage_SamplesOlderThanWindow_AreExcluded()
    {
        GameLoopSample[] samples = [Sample(0, 10), Sample(500, 2), Sample(1000, 4)];

        var averages = GameLoopStatistics.MovingAverage(samples, TimeSpan.FromSeconds(1));

        double[] expected = [10, 6, 3];
        Assert.Equal(expected, averages);
    }

    [Theory]
    [InlineData(1.9, 0.1, false)]
    [InlineData(2.1, 0.1, true)]
    [InlineData(10, 4, false)]
    [InlineData(13, 4, true)]
    public void IsOutlier_ComparedWithAverageAndFloor_ReturnsExpected(double work, double average, bool expected) =>
        Assert.Equal(expected, GameLoopStatistics.IsOutlier(Sample(0, work), average));

    private static void Record(GameLoopMonitor monitor, double workMilliseconds) => monitor.Record(
        TimeSpan.FromMilliseconds(workMilliseconds), TimeSpan.FromMilliseconds(50), 1, TimeSpan.Zero);

    private static GameLoopSample Sample(double atMilliseconds, double workMilliseconds) => new(
        TimeSpan.FromMilliseconds(atMilliseconds),
        TimeSpan.FromMilliseconds(workMilliseconds),
        TimeSpan.FromMilliseconds(50),
        1,
        TimeSpan.Zero);
}
