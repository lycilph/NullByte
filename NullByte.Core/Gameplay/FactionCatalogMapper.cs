using System.Collections.Immutable;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Gameplay;

public static class FactionCatalogMapper
{
    public static FactionCatalog Map(ProgressionCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return new FactionCatalog(catalog.Factions.Select(faction =>
            new FactionDefinition(
                faction.Id,
                faction.Name,
                faction.Description,
                new FactionRequirements(
                    faction.Requirements.HackingLevel,
                    faction.Requirements.BackdooredServers,
                    faction.Requirements.Money,
                    faction.Requirements.SkillLevels.ToDictionary(
                        item => Enum.Parse<SkillKind>(item.Key, ignoreCase: true),
                        item => item.Value),
                    faction.Requirements.InstalledAugmentations,
                    faction.Requirements.CompanyReputation),
                faction.Enemies,
                faction.WorkKinds.Select(kind => Enum.Parse<FactionWorkKind>(kind, ignoreCase: true)).ToArray())));
    }
}
