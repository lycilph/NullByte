using NullByte.Core.Gameplay.Programs;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;

namespace NullByte.Presentation.Tests.DarkWeb;

public sealed class ProgramListingAdvisorTests
{
    [Theory]
    [InlineData(ProgramCategory.Network, "NETWORK")]
    [InlineData(ProgramCategory.PortOpener, "PORT OPENER")]
    [InlineData(ProgramCategory.Root, "ROOT")]
    [InlineData(ProgramCategory.Utility, "UTILITY")]
    [InlineData((ProgramCategory)99, "UTILITY")]
    public void CategoryLabel_KnownOrUnknownCategory_ReturnsDisplayLabel(ProgramCategory category, string expected)
    {
        Assert.Equal(expected, ProgramListingAdvisor.CategoryLabel(category));
    }

    [Theory]
    [InlineData(0, "$0")]
    [InlineData(100, "$100")]
    [InlineData(1500000, "$1,500,000")]
    public void FormatMoney_WholeAmount_FormatsWithoutDecimals(decimal value, string expected)
    {
        Assert.Equal(expected, ProgramListingAdvisor.FormatMoney(value));
    }

    [Fact]
    public void FormatMoneyExact_Balance_FormatsWithTwoDecimals()
    {
        Assert.Equal("$142,650.00", ProgramListingAdvisor.FormatMoneyExact(142650m));
    }

    [Fact]
    public void ResolveBuyPresentation_Available_ReturnsEnabledBuyAction()
    {
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            "BruteSSH",
            1000m,
            isOwned: false,
            hasHostControls: true,
            money: 4000m,
            isBusy: false);

        Assert.True(presentation.CanBuy);
        Assert.False(presentation.IsUnaffordable);
        Assert.Equal("Buy", presentation.ButtonText);
        Assert.Equal("Buy BruteSSH for $1,000.", presentation.ButtonHelpText);
        Assert.Equal("Buy BruteSSH for $1,000", presentation.ButtonAutomationName);
    }

    [Fact]
    public void ResolveBuyPresentation_Owned_TakesPrecedenceOverLockedAndFunds()
    {
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            "BruteSSH",
            1000m,
            isOwned: true,
            hasHostControls: false,
            money: 0m,
            isBusy: true);

        Assert.False(presentation.CanBuy);
        Assert.False(presentation.IsUnaffordable);
        Assert.Equal("Acquired", presentation.ButtonText);
        Assert.Equal("Already owned.", presentation.ButtonHelpText);
        Assert.Equal("Acquired - already owned", presentation.ButtonAutomationName);
    }

    [Fact]
    public void ResolveBuyPresentation_MissingHostControls_TakesPrecedenceOverInsufficientFunds()
    {
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            "BruteSSH",
            1000m,
            isOwned: false,
            hasHostControls: false,
            money: 40m,
            isBusy: false);

        Assert.False(presentation.CanBuy);
        Assert.False(presentation.IsUnaffordable);
        Assert.Equal("Locked", presentation.ButtonText);
        Assert.Equal("Requires host controls (host.controls).", presentation.ButtonHelpText);
        Assert.Equal("Locked - requires host controls", presentation.ButtonAutomationName);
    }

    [Fact]
    public void ResolveBuyPresentation_InsufficientFunds_ReportsShortfallAndMarksUnaffordable()
    {
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            "SQLInject",
            1500000m,
            isOwned: false,
            hasHostControls: true,
            money: 142650m,
            isBusy: false);

        Assert.False(presentation.CanBuy);
        Assert.True(presentation.IsUnaffordable);
        Assert.Equal("Can't afford", presentation.ButtonText);
        Assert.Equal("Need $1,357,350 more.", presentation.ButtonHelpText);
        Assert.Equal("Can't afford - need $1,357,350 more", presentation.ButtonAutomationName);
    }

    [Fact]
    public void ResolveBuyPresentation_BusyAvailable_DisablesWithBusyReason()
    {
        var presentation = ProgramListingAdvisor.ResolveBuyPresentation(
            "BruteSSH",
            1000m,
            isOwned: false,
            hasHostControls: true,
            money: 4000m,
            isBusy: true);

        Assert.False(presentation.CanBuy);
        Assert.False(presentation.IsUnaffordable);
        Assert.Equal("Buy", presentation.ButtonText);
        Assert.Equal("Busy.", presentation.ButtonHelpText);
        Assert.Equal("Buy - busy", presentation.ButtonAutomationName);
    }

    [Theory]
    [InlineData(ProgramCategory.Network, ProgramListingFilter.All, true)]
    [InlineData(ProgramCategory.Network, ProgramListingFilter.Network, true)]
    [InlineData(ProgramCategory.Network, ProgramListingFilter.PortOpeners, false)]
    [InlineData(ProgramCategory.PortOpener, ProgramListingFilter.PortOpeners, true)]
    [InlineData(ProgramCategory.PortOpener, ProgramListingFilter.Network, false)]
    [InlineData(ProgramCategory.Root, ProgramListingFilter.Root, true)]
    [InlineData(ProgramCategory.Utility, ProgramListingFilter.Root, false)]
    public void MatchesFilter_CategoryFilters_MatchByCategory(
        ProgramCategory category,
        ProgramListingFilter filter,
        bool expected)
    {
        Assert.Equal(expected, ProgramListingAdvisor.MatchesFilter(category, isOwned: false, filter));
    }

    [Fact]
    public void MatchesFilter_Owned_MatchesOwnedOnly()
    {
        Assert.True(ProgramListingAdvisor.MatchesFilter(ProgramCategory.Utility, isOwned: true, ProgramListingFilter.Owned));
        Assert.False(ProgramListingAdvisor.MatchesFilter(ProgramCategory.Network, isOwned: false, ProgramListingFilter.Owned));
    }

    [Theory]
    [InlineData(ProgramListingFilter.All, "No programs are available.", "")]
    [InlineData(ProgramListingFilter.Owned, "You do not own any programs yet.", "")]
    [InlineData(ProgramListingFilter.Network, "No programs match this filter.", "Switch back to All offers.")]
    [InlineData(ProgramListingFilter.PortOpeners, "No programs match this filter.", "Switch back to All offers.")]
    [InlineData(ProgramListingFilter.Root, "No programs match this filter.", "Switch back to All offers.")]
    public void EmptyStateCopy_Filter_ReturnsExpectedMessageAndHint(
        ProgramListingFilter filter,
        string expectedMessage,
        string expectedHint)
    {
        Assert.Equal(expectedMessage, ProgramListingAdvisor.EmptyMessage(filter));
        Assert.Equal(expectedHint, ProgramListingAdvisor.EmptyHint(filter));
    }
}
