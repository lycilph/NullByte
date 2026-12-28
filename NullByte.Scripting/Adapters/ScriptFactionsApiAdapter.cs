using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptFactionsApiAdapter(ScriptApiAdapter core) : IScriptFactionsApi
{
    public async Task<IReadOnlyList<string>> GetFactionsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions.Select(faction => faction.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetInvitationsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions
            .Where(faction => faction.IsInvited && !faction.IsJoined)
            .Select(faction => faction.Id)
            .ToArray();

    public async Task<IReadOnlyList<string>> GetJoinedAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Factions
            .Where(faction => faction.IsJoined)
            .Select(faction => faction.Id)
            .ToArray();

    public async Task<ScriptFactionInfo?> GetInfoAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var state = await GetStateAsync().ConfigureAwait(false);
        var found = Find(state, faction);
        return found is null ? null : Map(found);
    }

    public async Task<double> GetReputationAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var found = Find(await GetStateAsync().ConfigureAwait(false), faction)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return found.Reputation;
    }

    public async Task<double> GetFavorAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var found = Find(await GetStateAsync().ConfigureAwait(false), faction)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return found.Favor;
    }

    private Task<FactionsQueryResult> GetStateAsync() =>
        core.QueryAsync(new GetFactionsQuery(), UnlockIds.FactionsInspect);

    private static FactionStandingQueryResult? Find(FactionsQueryResult state, string faction) =>
        ScriptNameMatching.Find(state.Factions, faction, item => item.Id, item => item.Name);

    private static ScriptFactionInfo Map(FactionStandingQueryResult faction) => new(
        faction.Id,
        faction.Description,
        faction.IsJoined,
        faction.IsInvited && !faction.IsJoined,
        faction.Reputation,
        faction.Favor,
        faction.WorkKinds.IsDefaultOrEmpty
            ? []
            : faction.WorkKinds.Select(kind => kind.ToString()).ToArray(),
        faction.Enemies.IsDefaultOrEmpty ? [] : faction.Enemies.ToArray());
}
