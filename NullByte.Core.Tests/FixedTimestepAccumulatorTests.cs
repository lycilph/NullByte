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
    public void AddElapsed_MultipleStepsAndRemainder_ReturnsAvailableStepsAndRetainsRemainder()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        var firstSteps = accumulator.AddElapsed(TimeSpan.FromMilliseconds(120));
        var secondSteps = accumulator.AddElapsed(TimeSpan.FromMilliseconds(40));

        Assert.Equal(2, firstSteps);
        Assert.Equal(3, secondSteps);
        Assert.Equal(3, accumulator.AvailableSteps);
        Assert.Equal(TimeSpan.FromMilliseconds(10), accumulator.Remainder);
    }

    [Fact]
    public void ConsumeSteps_SomeAvailableSteps_PreservesRemainingBacklog()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));
        accumulator.AddElapsed(TimeSpan.FromMilliseconds(260));

        accumulator.ConsumeSteps(2);

        Assert.Equal(3, accumulator.AvailableSteps);
        Assert.Equal(TimeSpan.FromMilliseconds(10), accumulator.Remainder);
    }

    [Fact]
    public void ConsumeSteps_AllAvailableSteps_LeavesOnlyFractionalRemainder()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));
        accumulator.AddElapsed(TimeSpan.FromMilliseconds(260));

        accumulator.ConsumeSteps(5);

        Assert.Equal(0, accumulator.AvailableSteps);
        Assert.Equal(TimeSpan.FromMilliseconds(10), accumulator.Remainder);
    }

    [Fact]
    public void ConsumeSteps_MoreThanAvailableSteps_ThrowsArgumentOutOfRangeException()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));
        accumulator.AddElapsed(TimeSpan.FromMilliseconds(50));

        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.ConsumeSteps(2));
    }

    [Fact]
    public void ConsumeSteps_NegativeCount_ThrowsArgumentOutOfRangeException()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));

        Assert.Throws<ArgumentOutOfRangeException>(() => accumulator.ConsumeSteps(-1));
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
    public void Reset_AccumulatorWithPendingStepsAndRemainder_ClearsAllAccumulatedTime()
    {
        var accumulator = new FixedTimestepAccumulator(TimeSpan.FromMilliseconds(50));
        accumulator.AddElapsed(TimeSpan.FromMilliseconds(120));

        accumulator.Reset();

        Assert.Equal(0, accumulator.AvailableSteps);
        Assert.Equal(TimeSpan.Zero, accumulator.Remainder);
    }
}
