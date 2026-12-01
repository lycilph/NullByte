using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Services;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Progression;

public sealed class AugmentationServiceTests
{
    private readonly ProgressionTestWorld world = new();

    private AugmentationService Augmentations => world.Augmentations;

    private void GiveReputationAndMoney(double reputation = 1000, double money = 100_000)
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", reputation);
        world.Player.AddMoney(money);
    }

    [Fact]
    public void Offers_list_only_what_the_joined_factions_sell()
    {
        Assert.Empty(Augmentations.GetOffers());

        world.JoinAlpha();

        var offers = Augmentations.GetOffers();

        Assert.Equal(["boost", "boost-two", "flux"], offers.Select(o => o.Augmentation.Name).ToArray());
        Assert.All(offers, offer => Assert.Equal("alpha", offer.Faction));
    }

    [Fact]
    public void Offers_for_one_faction_include_the_repeatable_augmentation()
    {
        world.JoinAlpha();
        world.Factions.UpdateInvitations();
        world.Factions.Join("gamma");

        var offers = Augmentations.GetOffers("gamma");

        Assert.Equal(["gamma-only", "flux"], offers.Select(o => o.Augmentation.Name).ToArray());
    }

    [Fact]
    public void Offers_say_why_an_augmentation_cannot_be_bought_yet()
    {
        world.JoinAlpha();

        AugmentationAvailability Availability(string name) => Augmentations.GetOffers().Single(o => o.Augmentation.Name == name).Availability;

        Assert.Equal(AugmentationAvailability.NeedsReputation, Availability("boost"));
        Assert.Equal(AugmentationAvailability.MissingPrerequisites, Availability("boost-two"));

        world.State.Factions.AddReputation("alpha", 1000);
        Assert.Equal(AugmentationAvailability.Available, Availability("boost"));         // $1000 of $1000

        world.Player.TrySpendMoney(1);
        Assert.Equal(AugmentationAvailability.NeedsMoney, Availability("boost"));
    }

    [Fact]
    public void Buying_queues_the_augmentation_and_takes_the_price()
    {
        GiveReputationAndMoney();
        string? bought = null;
        Augmentations.AugmentationPurchased += name => bought = name;
        var money = world.Player.Money;

        var result = Augmentations.Purchase("boost");

        Assert.True(result.Succeeded);
        Assert.Equal("boost", bought);
        Assert.Equal(["boost"], Augmentations.State.Queued);
        Assert.Equal(money - 1000, world.Player.Money, precision: 6);
        Assert.False(Augmentations.State.IsInstalled("boost"));                     // not yet
    }

    [Fact]
    public void Every_augmentation_bought_makes_the_next_one_dearer()
    {
        GiveReputationAndMoney();

        Assert.Equal(1000, Augmentations.GetOffers().Single(o => o.Augmentation.Name == "boost").Price, precision: 6);
        Augmentations.Purchase("boost");

        // boost-two costs $2000, times 1.9 for the one already bought.
        Assert.Equal(3800, Augmentations.GetOffers().Single(o => o.Augmentation.Name == "boost-two").Price, precision: 6);
    }

    [Fact]
    public void A_bought_augmentation_satisfies_the_prerequisite_of_the_next()
    {
        GiveReputationAndMoney();

        Assert.False(Augmentations.Purchase("boost-two").Succeeded);
        Augmentations.Purchase("boost");

        Assert.True(Augmentations.Purchase("boost-two").Succeeded);
    }

    [Fact]
    public void An_installed_augmentation_satisfies_a_prerequisite_too()
    {
        GiveReputationAndMoney();
        world.State.Augmentations.SetInstalled("boost", 1);

        Assert.True(Augmentations.Purchase("boost-two").Succeeded);
        Assert.Equal(2000, 100_000 + 1000 - world.Player.Money, precision: 6);          // no queue yet, so no extra price
    }

    [Fact]
    public void An_augmentation_cannot_be_bought_twice()
    {
        GiveReputationAndMoney();
        Augmentations.Purchase("boost");

        var again = Augmentations.Purchase("boost");

        Assert.False(again.Succeeded);
        Assert.Contains("already have", again.Message);
        Assert.Single(Augmentations.State.Queued);

        world.State.Augmentations.SetInstalled("boost-two", 1);
        Assert.False(Augmentations.Purchase("boost-two").Succeeded);
    }

    [Fact]
    public void Missing_reputation_or_money_stops_the_purchase_and_changes_nothing()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 99);
        world.Player.AddMoney(100_000);

        var needsReputation = Augmentations.Purchase("boost");
        Assert.False(needsReputation.Succeeded);
        Assert.Contains("reputation", needsReputation.Message);

        world.State.Factions.AddReputation("alpha", 1);
        world.Player.TrySpendMoney(world.Player.Money - 999);
        var needsMoney = Augmentations.Purchase("boost");
        Assert.False(needsMoney.Succeeded);
        Assert.Contains("costs", needsMoney.Message);

        Assert.Empty(Augmentations.State.Queued);
        Assert.Equal(999, world.Player.Money, precision: 6);
    }

    [Fact]
    public void The_reputation_has_to_be_with_the_faction_that_sells_it()
    {
        GiveReputationAndMoney(reputation: 0);
        world.Factions.UpdateInvitations();
        world.Factions.Join("gamma");
        world.State.Factions.AddReputation("gamma", 5000);

        var result = Augmentations.Purchase("boost", "alpha");

        Assert.False(result.Succeeded);
        Assert.Contains("alpha", result.Message);
    }

    [Fact]
    public void Without_a_faction_the_one_with_the_most_reputation_sells_it()
    {
        GiveReputationAndMoney(reputation: 5);
        world.Factions.UpdateInvitations();
        world.Factions.Join("gamma");
        world.State.Factions.AddReputation("gamma", 50);

        var offer = Augmentations.GetOffers().Single(o => o.Augmentation.Name == "flux");

        Assert.Equal("gamma", offer.Faction);
        Assert.True(Augmentations.Purchase("flux").Succeeded);
    }

    [Fact]
    public void Faction_arguments_are_checked()
    {
        GiveReputationAndMoney();

        Assert.Contains("not a member", Augmentations.Purchase("boost", "gamma").Message);        // not joined
        Assert.Contains("does not sell", Augmentations.Purchase("gamma-only", "alpha").Message);
        Assert.Contains("None of your factions", Augmentations.Purchase("gamma-only").Message);
        Assert.Contains("Unknown augmentation", Augmentations.Purchase("nonsense").Message);
    }

    [Fact]
    public void A_repeatable_augmentation_can_be_bought_again_at_a_higher_price()
    {
        GiveReputationAndMoney();
        var first = Augmentations.GetOffers().Single(o => o.Augmentation.Name == "flux");

        Assert.True(Augmentations.Purchase("flux").Succeeded);
        var second = Augmentations.GetOffers().Single(o => o.Augmentation.Name == "flux");

        Assert.Equal(AugmentationAvailability.Available, second.Availability);
        Assert.Equal(first.Price * 1.9 * 1.14, second.Price, precision: 6);                      // one bought, one level owned
        Assert.Equal(first.Reputation * 1.14, second.Reputation, precision: 9);
        Assert.True(Augmentations.Purchase("flux").Succeeded);
        Assert.Equal(2, Augmentations.State.GetQueuedCount("flux"));
    }

    [Fact]
    public void Installed_levels_of_a_repeatable_augmentation_count_towards_its_price()
    {
        GiveReputationAndMoney();
        world.State.Augmentations.SetInstalled("flux", 2);

        var offer = Augmentations.GetOffers().Single(o => o.Augmentation.Name == "flux");

        Assert.Equal(100 * 1.14 * 1.14, offer.Price, precision: 6);
    }

    [Fact]
    public void Augmentation_state_checks_what_it_is_given()
    {
        var state = new AugmentationState();

        Assert.Throws<ArgumentOutOfRangeException>(() => state.SetInstalled("x", 0));
        Assert.Equal(0, state.GetInstalledLevel("x"));
        Assert.Equal(0, state.GetQueuedCount("x"));
    }
}
