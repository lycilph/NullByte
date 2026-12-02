using System.Diagnostics;

namespace NullByte.Core.Domain.Progression;

/// <summary>
/// Every augmentation in the game. Immutable once loaded; names are matched ignoring case.
/// </summary>
[DebuggerDisplay("Augmentations: {Augmentations.Count}")]
public sealed class AugmentationCatalog
{
    private readonly Dictionary<string, AugmentationDefinition> byName;

    public AugmentationCatalog(IEnumerable<AugmentationDefinition> augmentations)
    {
        ArgumentNullException.ThrowIfNull(augmentations);

        Augmentations = augmentations.ToList();
        byName = new Dictionary<string, AugmentationDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var augmentation in Augmentations)
        {
            if (!byName.TryAdd(augmentation.Name, augmentation))
                throw new ArgumentException($"Duplicate augmentation '{augmentation.Name}'.", nameof(augmentations));
        }
    }

    public static AugmentationCatalog Empty { get; } = new([]);

    public IReadOnlyList<AugmentationDefinition> Augmentations { get; }

    public bool TryGet(string name, out AugmentationDefinition augmentation)
    {
        if (name is not null && byName.TryGetValue(name, out var found))
        {
            augmentation = found;
            return true;
        }

        augmentation = null!;
        return false;
    }

    /// <summary>Lists what a faction sells: its own augmentations, and every repeatable one.</summary>
    public IReadOnlyList<AugmentationDefinition> GetOfferedBy(string faction)
        => Augmentations
            .Where(augmentation => augmentation.Repeatable
                || augmentation.Factions.Contains(faction, StringComparer.OrdinalIgnoreCase))
            .ToList();
}
