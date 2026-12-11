using NullByte.Domain.Progression;

namespace NullByte.Domain.Tests.Progression;

public sealed class ProgressionStateTests
{
    [Fact]
    public void FactionState_ConvertReputationToFavor_PreservesFavorAndClearsRunState()
    {
        var state = new FactionState();
        state.Invite("ghostline");
        Assert.True(state.Join("ghostline"));
        state.AddReputation("ghostline", 125);
        state.AddFavor("ghostline", 25);
        state.Invite("nightwatch");

        state.ConvertReputationToFavor();

        Assert.Equal(150, state.GetFavor("ghostline"));
        Assert.Equal(0, state.GetReputation("ghostline"));
        Assert.Empty(state.Joined);
        Assert.Empty(state.Invited);
    }

    [Fact]
    public void FactionState_Join_RequiresInvitation()
    {
        var state = new FactionState();

        Assert.False(state.Join("ghostline"));
        Assert.True(state.Invite("ghostline"));
        Assert.True(state.Join("ghostline"));
        Assert.False(state.Invite("ghostline"));
    }

    [Fact]
    public void AugmentationState_InstallQueued_PreservesInstalledLevelsAndIncrementsCount()
    {
        var state = new AugmentationState();
        state.Queue("neuroflux-governor");
        state.Queue("neuroflux-governor");
        state.Queue("synaptic-bridge");

        state.InstallQueued();

        Assert.Equal(2, state.GetInstalledLevel("neuroflux-governor"));
        Assert.Equal(1, state.GetInstalledLevel("synaptic-bridge"));
        Assert.Empty(state.Queued);
        Assert.Equal(1, state.InstallCount);

        state.Queue("synaptic-bridge");
        state.InstallQueued();

        Assert.Equal(2, state.GetInstalledLevel("synaptic-bridge"));
        Assert.Equal(2, state.InstallCount);
    }
}
