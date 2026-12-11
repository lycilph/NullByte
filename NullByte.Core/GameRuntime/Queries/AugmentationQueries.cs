using System.Collections.Immutable;
using NullByte.Core.Gameplay;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Progression;

namespace NullByte.Core.GameRuntime.Queries;

public sealed record GetAugmentationStateQuery : IGameQuery<AugmentationStateView>;
public sealed record AugmentationStateView(
    ImmutableArray<AugmentationOfferView> Offers,
    ImmutableArray<string> Queue,
    ImmutableDictionary<string, int> Installed,
    int InstallCount);

internal sealed class GetAugmentationStateQueryHandler(AugmentationCatalog catalog, BalanceConfig balance)
    : IGameQueryHandler<GetAugmentationStateQuery, AugmentationStateView>
{
    public AugmentationStateView Handle(GetAugmentationStateQuery query, NullByte.Domain.GameState state) =>
        new(
            PurchaseAugmentationCommandHandler.GetOffers(catalog, balance, state).ToImmutableArray(),
            state.Augmentations.Queued.ToImmutableArray(),
            state.Augmentations.Installed.ToImmutableDictionary(StringComparer.OrdinalIgnoreCase),
            state.Augmentations.InstallCount);
}