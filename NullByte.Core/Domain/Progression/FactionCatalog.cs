using System.Diagnostics;

namespace NullByte.Core.Domain.Progression;

/// <summary>
/// Every faction in the game. Immutable once loaded; names are matched ignoring case.
/// </summary>
[DebuggerDisplay("Factions: {Factions.Count}")]
public sealed class FactionCatalog
{
    private readonly Dictionary<string, FactionDefinition> byName;

    public FactionCatalog(IEnumerable<FactionDefinition> factions)
    {
        ArgumentNullException.ThrowIfNull(factions);

        Factions = factions.ToList();
        byName = new Dictionary<string, FactionDefinition>(StringComparer.OrdinalIgnoreCase);

        foreach (var faction in Factions)
        {
            if (!byName.TryAdd(faction.Name, faction))
                throw new ArgumentException($"Duplicate faction '{faction.Name}'.", nameof(factions));
        }
    }

    public static FactionCatalog Empty { get; } = new([]);

    public IReadOnlyList<FactionDefinition> Factions { get; }

    public bool TryGet(string name, out FactionDefinition faction)
    {
        if (name is not null && byName.TryGetValue(name, out var found))
        {
            faction = found;
            return true;
        }

        faction = null!;
        return false;
    }
}
