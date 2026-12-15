using NullByte.Core.Gameplay.Progression;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetAugmentationStateQuery : IGameQuery<AugmentationStateView>;
public sealed record AugmentationStateView(
    ImmutableArray<AugmentationOfferView> Offers,
    ImmutableArray<string> Queue,
    ImmutableDictionary<string, int> Installed,
    int InstallCount)
{
    public ImmutableDictionary<string, double> FavorBeforeInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
    public ImmutableDictionary<string, double> FavorAfterInstallation { get; init; } =
        ImmutableDictionary<string, double>.Empty.WithComparers(StringComparer.OrdinalIgnoreCase);
}

internal sealed class GetAugmentationStateQueryHandler(AugmentationCatalog catalog, BalanceConfig balance)
    : IGameQueryHandler<GetAugmentationStateQuery, AugmentationStateView>
{
    public AugmentationStateView Handle(GetAugmentationStateQuery query, NullByte.Domain.GameState state)
    {
        var favorBefore = state.Factions.Favor.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase);
        var favorAfter = ConvertReputationToFavor(favorBefore, state.Factions.Reputation);
        return new AugmentationStateView(
            PurchaseAugmentationCommandHandler.GetOffers(catalog, balance, state).ToImmutableArray(),
            state.Augmentations.Queued.ToImmutableArray(),
            state.Augmentations.Installed.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            state.Augmentations.InstallCount)
        {
            FavorBeforeInstallation = favorBefore,
            FavorAfterInstallation = favorAfter
        };
    }

    private ImmutableDictionary<string, double> ConvertReputationToFavor(
        IReadOnlyDictionary<string, double> existingFavor,
        IReadOnlyDictionary<string, double> reputation)
    {
        var result = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (factionId, amount) in existingFavor)
            result[factionId] = amount;

        foreach (var factionId in existingFavor.Keys.Concat(reputation.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var favor = existingFavor.GetValueOrDefault(factionId);
            var remainingReputation = reputation.GetValueOrDefault(factionId);
            while (remainingReputation >= balance.FavorReputationBase * Math.Pow(balance.FavorReputationGrowth, favor))
            {
                remainingReputation -= balance.FavorReputationBase * Math.Pow(balance.FavorReputationGrowth, favor);
                favor += 1.0;
            }

            if (favor > 0)
                result[factionId] = favor;
        }

        return result.ToImmutable();
    }
}