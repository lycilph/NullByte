using NullByte.Domain.Players;
using System.Collections.ObjectModel;

namespace NullByte.Domain.Progression;

/// <summary>Immutable multipliers derived from installed augmentations for one game state.</summary>
public sealed class AugmentationModifiers
{
    private readonly IReadOnlyDictionary<AugmentationEffectKind, double> values;

    private AugmentationModifiers(IDictionary<AugmentationEffectKind, double> values)
    {
        this.values = new ReadOnlyDictionary<AugmentationEffectKind, double>(
            new Dictionary<AugmentationEffectKind, double>(values));
    }

    public static AugmentationModifiers Neutral { get; } = new(
        Enum.GetValues<AugmentationEffectKind>().ToDictionary(x => x, _ => 1d));

    public static AugmentationModifiers Calculate(AugmentationCatalog catalog, AugmentationState state)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(state);

        var values = Enum.GetValues<AugmentationEffectKind>().ToDictionary(x => x, _ => 1d);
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

    public double Get(AugmentationEffectKind modifier) => values.TryGetValue(modifier, out var value)
        ? value
        : throw new ArgumentOutOfRangeException(nameof(modifier), modifier, "Unknown augmentation modifier.");

    public static AugmentationEffectKind SkillLevel(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => AugmentationEffectKind.HackingSkill,
        SkillKind.Strength => AugmentationEffectKind.StrengthSkill,
        SkillKind.Defense => AugmentationEffectKind.DefenseSkill,
        SkillKind.Dexterity => AugmentationEffectKind.DexteritySkill,
        SkillKind.Agility => AugmentationEffectKind.AgilitySkill,
        SkillKind.Charisma => AugmentationEffectKind.CharismaSkill,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };

    public static AugmentationEffectKind SkillExperience(SkillKind skill) => skill switch
    {
        SkillKind.Hacking => AugmentationEffectKind.HackingExperience,
        SkillKind.Strength => AugmentationEffectKind.StrengthExperience,
        SkillKind.Defense => AugmentationEffectKind.DefenseExperience,
        SkillKind.Dexterity => AugmentationEffectKind.DexterityExperience,
        SkillKind.Agility => AugmentationEffectKind.AgilityExperience,
        SkillKind.Charisma => AugmentationEffectKind.CharismaExperience,
        _ => throw new ArgumentOutOfRangeException(nameof(skill), skill, "Unknown skill.")
    };
}
