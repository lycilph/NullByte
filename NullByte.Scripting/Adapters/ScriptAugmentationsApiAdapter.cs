using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Factions;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptAugmentationsApiAdapter(ScriptApiAdapter core) : IScriptAugmentationsApi
{
    public async Task<IReadOnlyList<string>> GetAugmentationsAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Offers.Select(offer => offer.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetInstalledAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Installed.Select(entry => entry.Id).ToArray();

    public async Task<IReadOnlyList<string>> GetQueuedAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).Queued.ToArray();

    public async Task<IReadOnlyList<string>> GetOfferedAsync(string faction)
    {
        faction = ScriptNameMatching.RequireName(faction, "faction");
        var state = await GetStateAsync().ConfigureAwait(false);
        var factionState = await core.QueryAsync(new GetFactionsQuery()).ConfigureAwait(false);
        var found = ScriptNameMatching.Find(factionState.Factions, faction, item => item.Id, item => item.Name)
            ?? throw new ScriptApiException("unknown-faction", $"Unknown faction: '{faction}'.");
        return state.Offers
            .Where(offer => string.Equals(offer.SellerFactionId, found.Id, StringComparison.OrdinalIgnoreCase))
            .Select(offer => offer.Id)
            .ToArray();
    }

    public async Task<ScriptAugmentationInfo?> GetInfoAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var state = await GetStateAsync().ConfigureAwait(false);
        var found = Find(state, augmentation);
        return found is null ? null : Map(found);
    }

    public async Task<decimal> GetPriceAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var found = Find(await GetStateAsync().ConfigureAwait(false), augmentation)
            ?? throw new ScriptApiException("unknown-augmentation", $"Unknown augmentation: '{augmentation}'.");
        return found.Price;
    }

    public async Task<double> GetReputationRequirementAsync(string augmentation)
    {
        augmentation = ScriptNameMatching.RequireName(augmentation, "augmentation");
        var found = Find(await GetStateAsync().ConfigureAwait(false), augmentation)
            ?? throw new ScriptApiException("unknown-augmentation", $"Unknown augmentation: '{augmentation}'.");
        return found.ReputationRequired;
    }

    public async Task<int> GetInstallCountAsync() =>
        (await GetStateAsync().ConfigureAwait(false)).InstallCount;

    private Task<AugmentationCatalogQueryResult> GetStateAsync() =>
        core.QueryAsync(new GetAugmentationCatalogQuery(), UnlockIds.AugmentationsInspect);

    private static AugmentationOfferQueryResult? Find(AugmentationCatalogQueryResult state, string augmentation) =>
        ScriptNameMatching.Find(state.Offers, augmentation, item => item.Id, item => item.Name);

    private static ScriptAugmentationInfo Map(AugmentationOfferQueryResult offer) => new(
        offer.Id,
        offer.Description,
        string.IsNullOrWhiteSpace(offer.SellerFactionId) ? [] : [offer.SellerFactionId],
        offer.Price,
        offer.ReputationRequired,
        offer.Prerequisites.IsDefaultOrEmpty ? [] : offer.Prerequisites.ToArray(),
        offer.Effects.IsDefaultOrEmpty
            ? new Dictionary<string, double>()
            : offer.Effects.ToDictionary(
                effect => ToLowerCamelCase(effect.Modifier.ToString()),
                effect => effect.Multiplier),
        offer.InstalledLevel,
        offer.QueuedCount,
        offer.Repeatable);

    private static string ToLowerCamelCase(string value) =>
        value.Length == 0 ? value : char.ToLowerInvariant(value[0]) + value[1..];
}
