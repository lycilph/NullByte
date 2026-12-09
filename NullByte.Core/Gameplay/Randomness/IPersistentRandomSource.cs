namespace NullByte.Core.Gameplay.Randomness;

/// <summary>
/// A random source whose position in its sequence can be saved and restored, so that loading a
/// save continues the same sequence instead of re-rolling outcomes.
/// </summary>
public interface IPersistentRandomSource : IRandomSource
{
    /// <summary>Gets the state that recreates this source at its current position.</summary>
    ulong State { get; }
}
