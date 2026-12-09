using NullByte.Core.GameRuntime;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class GameRuntimeOptionsTests
{
    [Fact]
    public void Constructor_Defaults_LimitsAccumulatedTimeToFiveSeconds()
    {
        var options = new GameRuntimeOptions();

        Assert.Equal(TimeSpan.FromSeconds(5), options.MaximumAccumulatedTime);
        Assert.Equal(GameRuntimeOptions.DefaultMaximumAccumulatedTime, options.MaximumAccumulatedTime);
    }

    [Fact]
    public void Constructor_CustomAccumulatedTimeLimit_IsKept()
    {
        var options = new GameRuntimeOptions(maximumAccumulatedTime: TimeSpan.FromSeconds(30));

        Assert.Equal(TimeSpan.FromSeconds(30), options.MaximumAccumulatedTime);
    }

    [Fact]
    public void Constructor_AccumulatedTimeLimitBelowOneStep_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GameRuntimeOptions(
            fixedStepDuration: TimeSpan.FromMilliseconds(50),
            maximumAccumulatedTime: TimeSpan.FromMilliseconds(49)));
    }

    [Fact]
    public void Constructor_AccumulatedTimeLimitOfExactlyOneStep_IsAccepted()
    {
        var options = new GameRuntimeOptions(
            fixedStepDuration: TimeSpan.FromMilliseconds(50),
            maximumAccumulatedTime: TimeSpan.FromMilliseconds(50));

        Assert.Equal(TimeSpan.FromMilliseconds(50), options.MaximumAccumulatedTime);
    }

    [Fact]
    public void Constructor_WithFixedStepLongerThanTheDefaultLimit_WidensTheDefaultInsteadOfFailing()
    {
        var options = new GameRuntimeOptions(fixedStepDuration: TimeSpan.FromSeconds(30));

        Assert.True(options.MaximumAccumulatedTime >= TimeSpan.FromSeconds(30));
    }
}
