using System.Collections.Immutable;
using NullByte.Core.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetFactionStateQuery : IGameQuery<FactionStateView>;

public sealed record FactionStateView(ImmutableArray<FactionStandingView> Factions);

public sealed record FactionStandingView(
    string Id,
    string Name,
    string Description,
    bool IsInvited,
    bool IsJoined,
    double Reputation,
    double Favor,
    string RequirementsText,
    ImmutableArray<string> WorkKinds,
    ImmutableArray<string> Enemies = default);

internal sealed class GetFactionStateQueryHandler(FactionCatalog catalog)
    : IGameQueryHandler<GetFactionStateQuery, FactionStateView>
{
    public FactionStateView Handle(GetFactionStateQuery query, NullByte.Domain.GameState state) =>
        new(catalog.Factions
            .Select(faction => new FactionStandingView(
                faction.Id,
                faction.Name,
                faction.Description,
                state.Factions.IsInvited(faction.Id),
                state.Factions.IsJoined(faction.Id),
                state.Factions.GetReputation(faction.Id),
                state.Factions.GetFavor(faction.Id),
                FormatRequirements(faction.Requirements),
                faction.WorkKinds.Select(kind => kind.ToString()).ToImmutableArray(),
                faction.Enemies.ToImmutableArray()))
            .ToImmutableArray());
    private static string FormatRequirements(FactionRequirements requirements)
    {
        var items = new List<string>();
        if (requirements.HackingLevel > 0) items.Add($"Hacking level {requirements.HackingLevel}");
        items.AddRange((requirements.BackdooredServers ?? []).Select(hostname => $"Backdoor {hostname}"));
        if (requirements.Money > 0) items.Add($"Money ${requirements.Money:N0}");
        items.AddRange((requirements.SkillLevels ?? new Dictionary<NullByte.Domain.Players.SkillKind, int>())
            .Select(item => $"{item.Key} level {item.Value}"));
        if (requirements.InstalledAugmentations > 0) items.Add($"{requirements.InstalledAugmentations} installed augmentations");
        items.AddRange((requirements.CompanyReputation ?? new Dictionary<string, double>())
            .Select(item => $"{item.Key} reputation {item.Value:N0}"));
        return items.Count == 0 ? "No additional requirements" : string.Join(Environment.NewLine, items);
    }
}
