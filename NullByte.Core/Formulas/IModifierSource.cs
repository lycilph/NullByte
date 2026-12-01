using NullByte.Core.Domain.Progression;

namespace NullByte.Core.Formulas;

/// <summary>
/// Tells the formulas how much better the player's augmentations have made something.
/// </summary>
public interface IModifierSource
{
    /// <summary>Gets the multiplier for a modifier: 1.0 if nothing changes it.</summary>
    double Get(ModifierKind kind);
}
