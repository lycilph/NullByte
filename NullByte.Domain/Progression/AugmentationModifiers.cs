using NullByte.Domain.Players;
using System.Collections.ObjectModel;

namespace NullByte.Domain.Progression;

/// <summary>Immutable multipliers derived from installed augmentations for one game state.</summary>
public sealed class AugmentationModifiers
{
    private readonly IReadOnlyDictionary<AugmentationModifier, double> values;

    private AugmentationModifiers(IDictionary<AugmentationModifier, double> values)
    {
        this.values = new ReadOnlyDictionary<AugmentationModifier, double>(
            new Dictionary<AugmentationModifier, double>(values));
    }

    public static AugmentationModifiers Neutral { get; } = new(
        Enum.GetValues<AugmentationModifier>().ToDictionary(x => x, _ => 1d));

    public static AugmentationModifiers Calculate(AugmentationCatalog catalog, AugmentationState state)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);

        var values = Enum.GetValues<AugmentationModifier>().ToDictionary(x => x, _ => 1d);
        foreach (var (id, level) in state.Installed)
        {
            if (level < 1)
                throw new InvalidOperationException($"Installed augmentation '{id}' has an invalid level.");
            if (!catalog.TryGet(id, out var definition) || definition is null)
                continue;

            foreach (var (modifier, factor) in definition.Effects)
            {
                var combined = values[modifier] * Math.Pow(factor, level);
                if (!double.IsFinite(combined) || combined <= 0)
                    throw new InvalidOperationException($"Installed augmentation '{id}' produced an invalid {modifier} multiplier.");
                values[modifier] = combined;
            }
        }

        return new AugmentationModifiers(values);
    }

    public double Get(AugmentationModifier modifier) => values.TryGetValue(modifier, out var value)
        ? value
        : throw new ArgumentOutOfRangeException(nameof(modifier), modifier, "Unknown augmentation modifier.");

    public static AugmentationModifier SkillLevel(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => AugmentationModifier.HackingSkill,
        SkillKind.Strength => AugmentationModifier.StrengthSkill,
        SkillKind.Defense => AugmentationModifier.DefenseSkill,
        SkillKind.Dexterity => AugmentationModifier.DexteritySkill,
        SkillKind.Agility => AugmentationModifier.AgilitySkill,
        SkillKind.Charisma => AugmentationModifier.CharismaSkill,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };

    public static AugmentationModifier SkillExperience(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => AugmentationModifier.HackingExperience,
        SkillKind.Strength => AugmentationModifier.StrengthExperience,
        SkillKind.Defense => AugmentationModifier.DefenseExperience,
        SkillKind.Dexterity => AugmentationModifier.DexterityExperience,
        SkillKind.Agility => AugmentationModifier.AgilityExperience,
        SkillKind.Charisma => AugmentationModifier.CharismaExperience,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };
}
