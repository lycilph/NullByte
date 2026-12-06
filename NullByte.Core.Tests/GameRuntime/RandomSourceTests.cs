using NullByte.Core.GameRuntime;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class RandomSourceTests
{
    [Fact]
    public void SystemRandomSource_NextDouble_ReturnsValueInExpectedRange()
    {
        var source = new SystemRandomSource();

        var value = source.NextDouble();

        Assert.InRange(value, 0, Math.BitDecrement(1.0));
    }
}
