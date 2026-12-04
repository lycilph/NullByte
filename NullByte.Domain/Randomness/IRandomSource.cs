namespace NullByte.Domain.Randomness;

public interface IRandomSource
{
    int NextInt(int minimumInclusive, int maximumExclusive);

    double NextDouble();
}
