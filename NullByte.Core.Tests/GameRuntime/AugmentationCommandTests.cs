using NullByte.Core.Gameplay;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Commands;
using NullByte.Domain;
using NullByte.Domain.Activities;
using NullByte.Domain.Gameplay;
using NullByte.Domain.Networking;
using NullByte.Domain.Players;
using NullByte.Domain.Progression;

namespace NullByte.Core.Tests.GameRuntime;

public sealed class AugmentationCommandTests
{
    private static readonly Actor Terminal = new(ActorKind.Terminal, string.Empty);

    [Fact]
    public void GetOffers_WhenPlayerHasNoFactionMembership_StillShowsLockedAugmentations()
    {
        var catalog = new AugmentationCatalog([CreateAugmentation("basic", 1000m, 1)]);
        var state = CreateState();

        var offers = PurchaseAugmentationCommandHandler.GetOffers(catalog, new BalanceConfig(), state);

        var offer = Assert.Single(offers);
        Assert.Equal("basic", offer.Id);
        Assert.Equal(AugmentationAvailability.NeedsFactionMembership, offer.Availability);
        Assert.Equal("lab", offer.SellerFactionId);
    }

    [Fact]
    public async Task PurchaseAugmentationCommand_WhenEligible_ChargesMoneyAndQueuesPurchase()
    {
        var augmentation = CreateAugmentation("basic", 1000m, 1);
        var catalog = new AugmentationCatalog([augmentation]);
        var state = CreateState();
        JoinFaction(state, "lab", 1);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseAugmentationCommandHandler(catalog, new BalanceConfig()));
        await using var game = CreateGame(state, handlers);

        var result = await game.SubmitAsync(
            new PurchaseAugmentationCommand("basic"),
            Terminal,
            TestContext.Current.CancellationToken);

        Assert.True(result.IsSuccess);
        Assert.Equal(9000m, state.Player.Money);
        Assert.Equal(["basic"], state.Augmentations.Queued);
        Assert.False(state.Augmentations.IsInstalled("basic"));
        Assert.Equal(1, state.Factions.GetReputation("lab"));
    }

    [Fact]
    public async Task PurchaseAugmentationCommand_WhenPrerequisiteIsQueued_AllowsFollowingPurchase()
    {
        var first = CreateAugmentation("first", 100m, 0);
        var second = CreateAugmentation("second", 200m, 0, prerequisites: ["first"]);
        var catalog = new AugmentationCatalog([first, second]);
        var state = CreateState();
        JoinFaction(state, "lab", 0);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseAugmentationCommandHandler(catalog, new BalanceConfig()));
        await using var game = CreateGame(state, handlers);

        var firstResult = await game.SubmitAsync(new PurchaseAugmentationCommand("first"), Terminal, TestContext.Current.CancellationToken);
        var secondResult = await game.SubmitAsync(new PurchaseAugmentationCommand("second"), Terminal, TestContext.Current.CancellationToken);

        Assert.True(firstResult.IsSuccess);
        Assert.True(secondResult.IsSuccess);
        Assert.Equal(new[] { "first", "second" }, state.Augmentations.Queued);
        Assert.Equal(100m + 200m * 1.9m, 10000m - state.Player.Money);
    }

    [Fact]
    public async Task PurchaseAugmentationCommand_WhenReputationIsInsufficient_RejectsWithoutChangingState()
    {
        var catalog = new AugmentationCatalog([CreateAugmentation("basic", 1000m, 10)]);
        var state = CreateState();
        JoinFaction(state, "lab", 9);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseAugmentationCommandHandler(catalog, new BalanceConfig()));
        await using var game = CreateGame(state, handlers);

        var result = await game.SubmitAsync(new PurchaseAugmentationCommand("basic"), Terminal, TestContext.Current.CancellationToken);

        Assert.Equal(CommandResultStatus.Rejected, result.Status);
        Assert.Equal("augmentation-reputation-required", result.Code);
        Assert.Equal(10000m, state.Player.Money);
        Assert.Empty(state.Augmentations.Queued);
    }

    [Fact]
    public async Task PurchaseAugmentationCommand_RepeatablePurchase_IncreasesPriceAndReputationRequirement()
    {
        var repeatable = new AugmentationDefinition(
            "flux", "Flux", "Repeatable test augmentation", [], 100m, 10, [],
            new Dictionary<AugmentationModifier, double> { [AugmentationModifier.HackingSkill] = 1.1 }, true);
        var catalog = new AugmentationCatalog([repeatable]);
        var state = CreateState();
        JoinFaction(state, "lab", 1000);
        var handlers = new CommandHandlerRegistry();
        handlers.Register(new PurchaseAugmentationCommandHandler(catalog, new BalanceConfig()));
        await using var game = CreateGame(state, handlers);

        var first = await game.SubmitAsync(new PurchaseAugmentationCommand("flux"), Terminal, TestContext.Current.CancellationToken);
        var moneyAfterFirst = state.Player.Money;
        var second = await game.SubmitAsync(new PurchaseAugmentationCommand("flux"), Terminal, TestContext.Current.CancellationToken);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(100m * 1.9m * 1.14m, moneyAfterFirst - state.Player.Money);
        Assert.Equal(2, state.Augmentations.GetQueuedCount("flux"));
    }

    private static AugmentationDefinition CreateAugmentation(
        string id, decimal price, double reputation, IReadOnlyList<string>? prerequisites = null) =>
        new(id, id, "Test augmentation", ["lab"], price, reputation, prerequisites ?? [],
            new Dictionary<AugmentationModifier, double> { [AugmentationModifier.HackingSkill] = 1.1 });

    private static GameState CreateState()
    {
        var network = new Network();
        var home = new Server(new ServerId(Guid.NewGuid()), "home", 0, 0, 1, 1, 8);
        network.AddServer(home);
        return new GameState(new Player(10000m, home.Id), network, DateTimeOffset.UtcNow);
    }

    private static void JoinFaction(GameState state, string factionId, double reputation)
    {
        state.Factions.Invite(factionId);
        state.Factions.Join(factionId);
        state.Factions.AddReputation(factionId, reputation);
    }

    private static Game CreateGame(GameState state, CommandHandlerRegistry handlers) =>
        new(state, handlers, AllowAllActorPolicy.Instance, activityCatalog: ActivityCatalog.Empty);
}
