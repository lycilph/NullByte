using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class RunResetTests
{
    [Fact]
    public void GameState_Construction_DoesNotInviteFactions()
    {
        var state = new GameState(TestSetup.Starter);

        Assert.False(state.Factions.IsInvited(GameContent.TestLabFactionId));
    }

    [Fact]
    public void RunReset_CreateFresh_InvitesEligibleFactionAndReturnsInvitation()
    {
        var fresh = RunReset.CreateFresh(TestSetup.Starter);

        Assert.True(fresh.State.Factions.IsInvited(GameContent.TestLabFactionId));
        var invitation = Assert.Single(fresh.Invitations);
        Assert.Equal(GameContent.TestLabFactionId, invitation.FactionId);
    }

    [Fact]
    public void RunReset_Prestige_InvitesFreshRunFactionsAgainstCarriedPermanentState()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition(
                    "lab",
                    "Lab",
                    "Lab.",
                    TestContent.Requirements(),
                    [],
                    [FactionWorkKind.Hacking]),
                new FactionDefinition(
                    "veterans",
                    "Veterans",
                    "Veterans.",
                    TestContent.Requirements(installed: 1),
                    [],
                    [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "boost",
                    "Boost",
                    "Boost.",
                    ["lab"],
                    0m,
                    0d,
                    [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)))
            ]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Content = content });
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("boost"), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var installed = Assert.IsType<AugmentationInstalled>(gameEvent);
                Assert.Equal("boost", installed.AugmentationId);
            },
            gameEvent => Assert.IsType<PrestigeCompleted>(gameEvent),
            gameEvent =>
            {
                var invited = Assert.IsType<FactionInvited>(gameEvent);
                Assert.Equal("lab", invited.FactionId);
            },
            gameEvent =>
            {
                var invited = Assert.IsType<FactionInvited>(gameEvent);
                Assert.Equal("veterans", invited.FactionId);
            });
    }
}
