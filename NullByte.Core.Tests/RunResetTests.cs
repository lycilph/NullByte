using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class RunResetTests
{
    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    private static ImmutableDictionary<AugmentationModifier, double> Effects(
        params (AugmentationModifier Modifier, double Factor)[] effects) =>
        effects.ToImmutableDictionary(effect => effect.Modifier, effect => effect.Factor);

    [Fact]
    public void GameState_Construction_DoesNotInviteFactions()
    {
        var state = new GameState(GameSetup.Starter);

        Assert.False(state.Factions.IsInvited(GameContent.TestLabFactionId));
    }

    [Fact]
    public void RunReset_CreateFresh_InvitesEligibleFactionAndReturnsInvitation()
    {
        var fresh = RunReset.CreateFresh(GameSetup.Starter);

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
                    new FactionRequirements(),
                    [],
                    [FactionWorkKind.Hacking]),
                new FactionDefinition(
                    "veterans",
                    "Veterans",
                    "Veterans.",
                    new FactionRequirements(InstalledAugmentations: 1),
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
                    Effects((AugmentationModifier.HackingSkill, 1.1d)))
            ]
        };
        var engine = TestGame.CreateEngine(GameSetup.Starter with { Content = content });
        ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        ExecuteSuccess(engine, new PurchaseAugmentationCommand("boost"), Actor.Terminal);
        engine.Commit();

        ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.Terminal);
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
