namespace NullByte.Core.Gameplay.Randomness;

/// <summary>
/// Supplies deterministic or production random values to gameplay use cases.
/// Values returned by NextDouble are in the inclusive-zero, exclusive-one range.
/// </summary>
public interface IRandomSource
{
    double NextDouble();
}
