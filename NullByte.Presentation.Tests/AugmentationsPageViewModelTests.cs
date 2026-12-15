using NullByte.Core.Gameplay.Progression;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class AugmentationsPageViewModelTests
{
    [Fact]
    public void AugmentationItemViewModel_ProjectsOfferAvailabilityAndRequirements()
    {
        var item = new AugmentationItemViewModel(new AugmentationOfferView(
            "test-augmentation",
            "Test Augmentation",
            "A test enhancement.",
            "test-lab",
            1000m,
            1,
            false,
            AugmentationAvailability.Available,
            ["neural-boost"],
            0,
            0,
            new Dictionary<string, double> { ["HackingSkill"] = 1.1 }));

        Assert.Equal("Test Augmentation", item.Name);
        Assert.Equal("test-lab", item.SellerFactionId);
        Assert.Equal(1000m, item.Price);
        Assert.Equal("neural-boost", item.PrerequisitesText);
        Assert.Contains("HackingSkill", item.EffectsText);
        Assert.Equal("Available", item.AvailabilityText);
        Assert.True(item.CanPurchase);
    }


    [Fact]
    public void AugmentationItemViewModel_WhenReputationCrossesRequirement_ReportsThresholdCrossing()
    {
        var item = new AugmentationItemViewModel(new AugmentationOfferView(
            "test-augmentation", "Test Augmentation", "A test enhancement.", "test-lab",
            1000m, 1, false, AugmentationAvailability.NeedsReputation, [], 0, 0, new Dictionary<string, double>()));

        Assert.False(item.IsReputationRequirementCrossed(0, 0.9));
        Assert.True(item.IsReputationRequirementCrossed(0.9, 1));
        Assert.False(item.IsReputationRequirementCrossed(1, 1.1));
    }

    [Fact]
    public void AugmentationItemViewModel_WhenFactionMembershipIsRequired_ShowsLockedStatus()
    {
        var item = new AugmentationItemViewModel(new AugmentationOfferView(
            "test-augmentation", "Test Augmentation", "A test enhancement.", "test-lab",
            1000m, 1, false, AugmentationAvailability.NeedsFactionMembership, [], 0, 0, new Dictionary<string, double>()));

        Assert.Equal("Join a selling faction", item.AvailabilityText);
        Assert.False(item.CanPurchase);
    }

    [Fact]
    public void AugmentationItemViewModel_WhenFundsAreInsufficient_DisablesPurchase()
    {
        var item = new AugmentationItemViewModel(new AugmentationOfferView(
            "test-augmentation", "Test Augmentation", "A test enhancement.", "test-lab",
            1000m, 1, false, AugmentationAvailability.NeedsMoney, [], 0, 0, new Dictionary<string, double>()));

        Assert.Equal("Insufficient funds", item.AvailabilityText);
        Assert.False(item.CanPurchase);
    }
}
