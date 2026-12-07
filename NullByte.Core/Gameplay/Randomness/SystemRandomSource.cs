namespace NullByte.Core.Gameplay.Randomness;

/// <summary>
/// Production random source for game mechanics.
/// </summary>
public sealed class SystemRandomSource : IRandomSource
{
    public double NextDouble() => Random.Shared.NextDouble();
}
