namespace NullByte.Core.Gameplay.Randomness;

/// <summary>
/// SplitMix64 generator with a single 64-bit state. It is not cryptographic; it exists so game
/// randomness is reproducible from a saved state. Instances are used by the game-owner thread only.
/// </summary>
public sealed class SeededRandomSource : IPersistentRandomSource
{
    private ulong state;

    public SeededRandomSource(ulong state) => this.state = state;

    public ulong State => state;

    /// <summary>Creates a source with a fresh, unpredictable state.</summary>
    public static SeededRandomSource CreateUnseeded() =>
        new(BitConverter.ToUInt64(System.Security.Cryptography.RandomNumberGenerator.GetBytes(sizeof(ulong))));

    public double NextDouble()
    {
        state += 0x9E3779B97F4A7C15UL;
        var value = state;
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        value ^= value >> 31;

        // The top 53 bits map exactly onto a double in [0, 1).
        return (value >> 11) * (1.0 / (1UL << 53));
    }
}
