using System.Diagnostics;
using NullByte.Core.Domain.Progression;

namespace NullByte.Core.Formulas;

/// <summary>
/// The multipliers the player's installed augmentations give, worked out once.
/// </summary>
/// <remarks>
/// Augmentations only change when they are installed, and installing them starts a new
/// session, so these never change while a game runs. Queued (bought but not installed)
/// augmentations do nothing yet.
/// </remarks>
[DebuggerDisplay("Modifiers: {values.Count}")]
public sealed class PlayerModifiers : IModifierSource
{
    private readonly Dictionary<ModifierKind, double> values;

    public PlayerModifiers(IReadOnlyDictionary<ModifierKind, double>? values = null)
    {
        this.values = new Dictionary<ModifierKind, double>();

        foreach (var (kind, value) in values ?? new Dictionary<ModifierKind, double>())
        {
            if (!double.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(values), value, $"The multiplier for {kind} must be finite and positive.");

            this.values[kind] = value;
        }
    }

    /// <summary>No augmentations: every multiplier is 1.0.</summary>
    public static PlayerModifiers None { get; } = new();

    /// <summary>
    /// Works out the multipliers of the installed augmentations. Several augmentations that
    /// change the same thing multiply together; a repeatable one counts once for every level.
    /// </summary>
    public static PlayerModifiers From(AugmentationCatalog catalog, AugmentationState state)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);

        var totals = new Dictionary<ModifierKind, double>();

        foreach (var (name, level) in state.Installed)
        {
            // An augmentation the game no longer has has nothing left to give.
            if (!catalog.TryGet(name, out var augmentation))
                continue;

            foreach (var (kind, value) in augmentation.Effects)
                totals[kind] = totals.GetValueOrDefault(kind, 1.0) * Math.Pow(value, level);
        }

        return new PlayerModifiers(totals);
    }

    public double Get(ModifierKind kind) => values.GetValueOrDefault(kind, 1.0);
}
