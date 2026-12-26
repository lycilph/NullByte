using NullByte.Core.Content;
using NullByte.Core.Runtime;
using System.Collections.Immutable;

namespace NullByte.Core.Gameplay.Augmentations;

/// <summary>Immutable multipliers derived from installed augmentations for one game state.</summary>
internal sealed class AugmentationModifiers
{
    private readonly ImmutableDictionary<AugmentationModifier, double> values;

    private AugmentationModifiers(ImmutableDictionary<AugmentationModifier, double> values)
    {
        this.values = values;
    }

    public static AugmentationModifiers Neutral { get; } = new(
        Enum.GetValues<AugmentationModifier>().ToImmutableDictionary(modifier => modifier, _ => 1d));

    public static AugmentationModifiers Calculate(GameContent content, IAugmentationStateView state)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(state);

        var builder = Enum.GetValues<AugmentationModifier>()
            .ToDictionary(modifier => modifier, _ => 1d);
        foreach (var (id, level) in state.Installed)
        {
            if (level < 1)
                throw new InvalidOperationException($"Installed augmentation '{id}' has an invalid level.");
            var definition = content.FindAugmentation(id);
            if (definition is null)
                continue;

            foreach (var (modifier, factor) in definition.Effects)
            {
                var combined = builder[modifier] * Math.Pow(factor, level);
                if (!double.IsFinite(combined) || combined <= 0d)
                {
                    throw new InvalidOperationException(
                        $"Installed augmentation '{id}' produced an invalid {modifier} multiplier.");
                }
                builder[modifier] = combined;
            }
        }

        return new AugmentationModifiers(builder.ToImmutableDictionary());
    }

    public double Get(AugmentationModifier modifier) =>
        values.TryGetValue(modifier, out var value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(modifier), modifier, "Unknown augmentation modifier.");
}
