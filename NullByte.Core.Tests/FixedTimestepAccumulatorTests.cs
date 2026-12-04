using NullByte.Core.Time;

namespace NullByte.Core.Tests;

public sealed class FixedTimestepAccumulatorTests
{
    [Fact]
    public void AddElapsed_LessThanOneStep_RetainsElapsedTimeAsRemainder()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        var steps = accumulator.AddElapsed(TimeSpan.FromMilliseconds(20));

        Assert.Equal(0, steps);
        Assert.Equal(TimeSpan.FromMilliseconds(20), accumulator.Remainder);
    }

    [Fact]
    public void AddElapsed_MultipleStepsAndRemainder_ReturnsStepCountAndRetainsRemainder()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        var firstSteps = accumulator.AddElapsed(TimeSpan.FromMilliseconds(120));
        var secondSteps = accumulator.AddElapsed(TimeSpan.FromMilliseconds(40));

        Assert.Equal(2, firstSteps);
        Assert.Equal(1, secondSteps);
        Assert.Equal(TimeSpan.FromMilliseconds(10), accumulator.Remainder);
    }

    [Fact]
    public void AddElapsed_ZeroElapsedTime_DoesNotChangeAccumulator()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        accumulator.AddElapsed(TimeSpan.FromMilliseconds(20));
        var steps = accumulator.AddElapsed(TimeSpan.Zero);

        Assert.Equal(0, steps);
        Assert.Equal(TimeSpan.FromMilliseconds(20), accumulator.Remainder);
    }

    [Fact]
    public void AddElapsed_NegativeElapsedTime_ThrowsArgumentOutOfRangeException()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.AddElapsed(TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public void Construct_NonPositiveFixedStep_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedTimestepAccumulator(TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(-1)));
    }

    [Fact]
    public void Reset_AccumulatorWithRemainder_ClearsRemainder()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));
        accumulator.AddElapsed(TimeSpan.FromMilliseconds(20));

        accumulator.Reset();

        Assert.Equal(TimeSpan.Zero, accumulator.Remainder);
    }
}
