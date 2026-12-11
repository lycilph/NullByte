using System.Collections.Immutable;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class FactionsPageViewModelTests
{
    [Fact]
    public void FactionItemViewModel_Update_ProjectsMembershipAndAvailableWork()
    {
        var item = new FactionItemViewModel(CreateView(isInvited: true, isJoined: false, "Hacking"));

        Assert.Equal("Invitation received", item.MembershipStatus);
        Assert.True(item.CanJoin);
        Assert.False(item.CanStartHackingWork);
        Assert.True(item.HasHackingWork);
        Assert.False(item.HasFieldWork);

        item.Update(CreateView(isInvited: false, isJoined: true, "Hacking", "Field"));

        Assert.Equal("Member", item.MembershipStatus);
        Assert.False(item.CanJoin);
        Assert.True(item.CanStartHackingWork);
        Assert.True(item.CanStartFieldWork);
        Assert.False(item.CanStartSecurityWork);
    }

    private static FactionStandingView CreateView(bool isInvited, bool isJoined, params string[] workKinds) =>
        new(
            "ghostline",
            "Ghostline",
            "A faction description.",
            isInvited,
            isJoined,
            125,
            4,
            "Hacking level 10",
            workKinds.ToImmutableArray());
}
