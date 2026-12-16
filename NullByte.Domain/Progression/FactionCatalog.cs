using System.Collections.ObjectModel;

namespace NullByte.Domain.Progression;

public sealed class FactionCatalog
{
    private readonly IReadOnlyDictionary<string, Faction> byId;

    public FactionCatalog(IEnumerable<Faction> factions)
    {
        ArgumentNullException.ThrowIfNull(factions);
        var items = factions.ToArray();
        if (items.Any(x => string.IsNullOrWhiteSpace(x.Id) || string.IsNullOrWhiteSpace(x.Name) || string.IsNullOrWhiteSpace(x.Description)))
            throw new ArgumentException("Faction identity and descriptive fields are required.", nameof(factions));
        var map = new Dictionary<string, Faction>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item.Requirements);
            if (!map.TryAdd(item.Id, item))
                throw new ArgumentException($"Faction '{item.Id}' is duplicated.", nameof(factions));
            if (item.Requirements.HackingLevel < 0 || item.Requirements.Money < 0 || item.Requirements.InstalledAugmentations < 0)
                throw new ArgumentException($"Faction '{item.Id}' has invalid requirements.", nameof(factions));
            if (item.WorkKinds.Count == 0 || item.WorkKinds.Distinct().Count() != item.WorkKinds.Count)
                throw new ArgumentException($"Faction '{item.Id}' must define unique work types.", nameof(factions));
        }

        foreach (var item in items)
        {
            if (item.Enemies.Any(enemy => !map.ContainsKey(enemy) || enemy.Equals(item.Id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"Faction '{item.Id}' references an invalid enemy.", nameof(factions));
        }

        byId = new ReadOnlyDictionary<string, Faction>(map);
    }

    public IReadOnlyCollection<Faction> Factions => byId.Values.ToArray();
    public static FactionCatalog Empty { get; } = new([]);
    public bool TryGet(string id, out Faction? definition) => byId.TryGetValue(id, out definition);
    public Faction Get(string id) => byId.TryGetValue(id, out var value)
        ? value
        : throw new KeyNotFoundException($"Faction '{id}' was not found.");
}
