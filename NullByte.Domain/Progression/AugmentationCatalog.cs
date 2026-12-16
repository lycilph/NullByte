using System.Collections.ObjectModel;

namespace NullByte.Domain.Progression;

public sealed class AugmentationCatalog
{
    private readonly IReadOnlyDictionary<string, Augmentation> byId;

    public AugmentationCatalog(IEnumerable<Augmentation> augmentations)
    {
        ArgumentNullException.ThrowIfNull(augmentations);
        var items = augmentations.ToArray();
        var map = new Dictionary<string, Augmentation>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Description))
                throw new ArgumentException("Augmentation identity and descriptive fields are required.", nameof(augmentations));
            if (item.BasePrice < 0 || !double.IsFinite(item.BaseReputation) || item.BaseReputation < 0)
                throw new ArgumentException($"Augmentation '{item.Id}' has invalid purchase requirements.", nameof(augmentations));
            if (item.Effects.Count == 0 || item.Effects.Any(effect => !double.IsFinite(effect.Value) || effect.Value <= 0))
                throw new ArgumentException($"Augmentation '{item.Id}' has invalid effects.", nameof(augmentations));
            if (!map.TryAdd(item.Id, item))
                throw new ArgumentException($"Augmentation '{item.Id}' is duplicated.", nameof(augmentations));
        }

        foreach (var item in items)
        {
            if (item.Prerequisites.Any(id => !map.ContainsKey(id) || id.Equals(item.Id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Augmentation '{item.Id}' references an invalid prerequisite.", nameof(augmentations));
        }

        byId = new ReadOnlyDictionary<string, Augmentation>(map);
    }

    public IReadOnlyCollection<Augmentation> Augmentations => byId.Values.ToArray();
    public bool TryGet(string id, out Augmentation? definition) => byId.TryGetValue(id, out definition);
    public Augmentation Get(string id) => byId.TryGetValue(id, out var value)
        ? value
        : throw new KeyNotFoundException($"Augmentation '{id}' was not found.");
}
