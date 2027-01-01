using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.EventRules;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;
using System.Collections.Immutable;
using System.Reactive.Concurrency;

namespace NullByte.Core.Tests;

public sealed class FactionAugmentationTests
{
    private static CancellationToken TestCancellation => TestContext.Current.CancellationToken;

    private static GameContent FactionContentWith(params FactionDefinition[] factions) =>
        new() { Factions = [.. factions] };

    private static GameEngine CreateEngineWithTestLabReputation(GameSetup? setup = null)
    {
        var resolved = setup ?? TestSetup.Starter;
        resolved = resolved with
        {
            Balance = resolved.Balance with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(resolved);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.System);
        TestGame.ExecuteSuccess(engine, new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.System);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        TestGame.ExecuteSuccess(engine, new StopActivityCommand(), Actor.System);
        engine.Commit();
        return engine;
    }

    [Fact]
    public void GetFactionsQuery_StarterContent_InvitesRequirementFreeTestLab()
    {
        var engine = TestGame.CreateEngine();

        var view = engine.ExecuteQuery(new GetFactionsQuery());

        var testLab = Assert.Single(view.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.True(testLab.IsInvited);
        Assert.False(testLab.IsJoined);
        Assert.Equal(0d, testLab.Reputation);
        Assert.Equal(0d, testLab.Favor);
        Assert.Equal("No additional requirements", testLab.RequirementsText);
        Assert.Equal([FactionWorkKind.Hacking], testLab.WorkKinds);
        var ghostline = Assert.Single(view.Factions, faction => faction.Id == GameContent.GhostlineFactionId);
        Assert.False(ghostline.IsInvited);
        Assert.Equal("Hacking level 3, $5,000", ghostline.RequirementsText);
    }

    [Fact]
    public void ApplyRuleCommand_EvaluateFactionInvitations_InvitesNewlyEligibleFactionsAndEmitsEvents()
    {
        var startingExperience = HackingFormulas.CalculateExperienceForLevel(3, TestBalance.Default);
        var engine = TestGame.CreateEngine(TestSetup.Starter with
        {
            StartingHackingExperience = startingExperience
        });
        var earned = engine.ExecuteCommand(new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(earned.IsSuccess);
        Assert.Contains(
            publication.Events,
            gameEvent => gameEvent is RuleApplied { RuleId: TestRuleIds.EvaluateFactionInvitationsId });
        Assert.Contains(
            publication.Events,
            gameEvent => gameEvent is FactionInvited { FactionId: GameContent.GhostlineFactionId });
        var view = engine.ExecuteQuery(new GetFactionsQuery());
        Assert.True(Assert.Single(view.Factions, faction => faction.Id == GameContent.GhostlineFactionId).IsInvited);
        Assert.False(Assert.Single(view.Factions, faction => faction.Id == GameContent.NightwatchFactionId).IsInvited);
    }

    [Fact]
    public void ApplyRuleCommand_EvaluateFactionInvitations_WhenNothingNew_IsSuccessfulNoOp()
    {
        var engine = TestGame.CreateEngine();
        var triggering = new MoneyEarned(0m, 0m, "test", Actor.Terminal);

        var result = engine.ExecuteCommand(
            new ApplyRuleCommand(TestRuleIds.EvaluateFactionInvitationsId, triggering),
            Actor.System);

        Assert.True(result.IsSuccess);
        Assert.False(result.Value);
        Assert.Empty(engine.Commit().Events);
    }

    [Fact]
    public void JoinFactionCommand_InvitedFaction_JoinsAndEmitsEventThenRejectsRepeat()
    {
        var engine = TestGame.CreateEngine();

        var joined = engine.ExecuteCommand(new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        var publication = engine.Commit();
        var repeated = engine.ExecuteCommand(new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        var notInvited = engine.ExecuteCommand(new JoinFactionCommand(GameContent.GhostlineFactionId), Actor.Terminal);
        var unknown = engine.ExecuteCommand(new JoinFactionCommand("missing"), Actor.Terminal);

        Assert.True(joined.IsSuccess);
        Assert.Equal(GameContent.TestLabFactionId, joined.Value);
        var joinedEvent = Assert.IsType<FactionJoined>(Assert.Single(publication.Events));
        Assert.Equal(GameContent.TestLabFactionId, joinedEvent.FactionId);
        Assert.Equal("faction-already-joined", repeated.RejectionCode);
        Assert.Equal("faction-invitation-required", notInvited.RejectionCode);
        Assert.Equal("faction-not-found", unknown.RejectionCode);
        Assert.Empty(engine.Commit().Events);
        var view = engine.ExecuteQuery(new GetFactionsQuery());
        var testLab = Assert.Single(view.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.True(testLab.IsJoined);
        Assert.False(testLab.IsInvited);
    }

    [Fact]
    public void JoinFactionCommand_EnemyMembership_IsRejectedWithoutMutation()
    {
        var content = FactionContentWith(
            new FactionDefinition("alpha", "Alpha", "Alpha faction.", TestContent.Requirements(), ["beta"], [FactionWorkKind.Hacking]),
            new FactionDefinition("beta", "Beta", "Beta faction.", TestContent.Requirements(), ["alpha"], [FactionWorkKind.Hacking]));
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Content = content });
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("alpha"), Actor.Terminal);
        engine.Commit();

        var beta = engine.ExecuteCommand(new JoinFactionCommand("beta"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.False(beta.IsSuccess);
        Assert.Equal("faction-enemy-membership", beta.RejectionCode);
        Assert.Empty(publication.Events);
        var view = engine.ExecuteQuery(new GetFactionsQuery());
        Assert.True(Assert.Single(view.Factions, faction => faction.Id == "alpha").IsJoined);
        var betaView = Assert.Single(view.Factions, faction => faction.Id == "beta");
        Assert.False(betaView.IsJoined);
        Assert.True(betaView.IsInvited);
        Assert.True(betaView.IsBlockedByEnemy);
    }

    [Fact]
    public void StartFactionWorkCommand_JoinedFaction_StartsHackingActivityAndEmitsEvent()
    {
        var engine = TestGame.CreateEngine();
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new FactionWorkStartResult(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Focused),
            result.Value);
        var started = Assert.IsType<ActivityStarted>(Assert.Single(publication.Events));
        Assert.Equal(
            new ActivityTarget.FactionWork(GameContent.TestLabFactionId, FactionWorkKind.Hacking),
            started.Target);
        Assert.Equal(ActivityMode.Focused, started.Mode);
        var activity = publication.View.Activity;
        Assert.NotNull(activity);
        Assert.Equal(
            new ActivityTarget.FactionWork(GameContent.TestLabFactionId, FactionWorkKind.Hacking),
            activity.Target);
        Assert.Equal(new ActivityLabelView("Test Lab", "Hacking"), activity.Label);
        Assert.Equal(ActivityMode.Focused, activity.Mode);
        Assert.Equal(TimeSpan.Zero, activity.Elapsed);
        Assert.Equal(0d, activity.FactionReputationGained);
        Assert.Equal(0d, activity.ExperienceGained.GetValueOrDefault("hacking"));
    }

    [Fact]
    public void StartFactionWorkCommand_InvalidRequests_AreRejectedWithoutMutation()
    {
        var engine = TestGame.CreateEngine();

        var nonMember = engine.ExecuteCommand(new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();
        var fieldWork = engine.ExecuteCommand(
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Field),
            Actor.Terminal);
        var unknown = engine.ExecuteCommand(new StartFactionWorkCommand("missing"), Actor.Terminal);
        var invalidMode = engine.ExecuteCommand(
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, (ActivityMode)99),
            Actor.Terminal);
        var first = engine.ExecuteCommand(new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        var alreadyRunning = engine.ExecuteCommand(new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("faction-membership-required", nonMember.RejectionCode);
        Assert.Equal("faction-work-unavailable", fieldWork.RejectionCode);
        Assert.Equal("faction-not-found", unknown.RejectionCode);
        Assert.Equal("activity-invalid", invalidMode.RejectionCode);
        Assert.True(first.IsSuccess);
        Assert.Equal("activity-already-running", alreadyRunning.RejectionCode);
        var started = Assert.IsType<ActivityStarted>(Assert.Single(publication.Events));
        Assert.Equal(
            new ActivityTarget.FactionWork(GameContent.TestLabFactionId, FactionWorkKind.Hacking),
            started.Target);
    }

    [Fact]
    public void Advance_FactionWork_EarnsReputationAndExperience()
    {
        var engine = TestGame.CreateEngine();
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();
        var expectedReputation = 10d * 1d / 975d * 0.05d;

        Assert.Equal(0.05d, publication.View.Player.HackingExperience, 8);
        Assert.NotNull(publication.View.Activity);
        Assert.Equal(TimeSpan.FromMilliseconds(50), publication.View.Activity.Elapsed);
        Assert.Equal(0.05d, publication.View.Activity.ExperienceGained.GetValueOrDefault("hacking"), 8);
        Assert.Equal(expectedReputation, publication.View.Activity.FactionReputationGained, 10);
        Assert.Equal(0m, publication.View.Player.Money);
        var view = engine.ExecuteQuery(new GetFactionsQuery());
        var testLab = Assert.Single(view.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.Equal(expectedReputation, testLab.Reputation, 10);
    }

    [Fact]
    public void Advance_BackgroundFactionWork_AppliesRewardFactor()
    {
        var engine = TestGame.CreateEngine();
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Background),
            Actor.Terminal);
        engine.Commit();

        TestGame.RunSteps(engine, 1);
        var publication = engine.Commit();

        Assert.Equal(0.04d, publication.View.Player.HackingExperience, 8);
        Assert.Equal(10d * 1d / 975d * 0.8d * 0.05d, publication.View.Activity!.FactionReputationGained, 10);
    }

    [Fact]
    public void FactionFormulas_ConvertReputationToFavor_ConvertsIncrementallyAwayFromBase()
    {
        var favor = FactionFormulas.ConvertReputationToFavor(
            new Dictionary<string, double> { [GameContent.TestLabFactionId] = 1d },
            new Dictionary<string, double> { [GameContent.TestLabFactionId] = 510d },
            TestBalance.Default);
        var unchanged = FactionFormulas.ConvertReputationToFavor(
            new Dictionary<string, double> { [GameContent.TestLabFactionId] = 1d },
            new Dictionary<string, double> { [GameContent.TestLabFactionId] = 509.99d },
            TestBalance.Default);

        Assert.Equal(2d, favor[GameContent.TestLabFactionId]);
        Assert.Equal(1d, unchanged[GameContent.TestLabFactionId]);
    }

    [Fact]
    public void GetAugmentationCatalogQuery_WithoutMembership_ShowsLockedStarterOffer()
    {
        var engine = TestGame.CreateEngine();

        var catalog = engine.ExecuteQuery(new GetAugmentationCatalogQuery());

        var offer = Assert.Single(catalog.Offers, item => item.Id == GameContent.TestAugmentationId);
        Assert.Equal("test-lab", offer.SellerFactionId);
        Assert.Equal(["test-lab"], offer.SellerFactionIds);
        Assert.Equal(1_000m, offer.Price);
        Assert.Equal(1d, offer.ReputationRequired);
        Assert.False(offer.Repeatable);
        Assert.Equal(AugmentationAvailability.NeedsFactionMembership, offer.Availability);
        var effect = Assert.Single(offer.Effects);
        Assert.Equal(AugmentationModifier.HackingSkill, effect.Modifier);
        Assert.Equal(1.10d, effect.Multiplier);
        Assert.Empty(catalog.Queued);
        Assert.Empty(catalog.Installed);
        Assert.Equal(0, catalog.InstallCount);
    }

    [Fact]
    public void GetAugmentationCatalogQuery_MultiSellerAndRepeatable_ReturnsAllSellerIds()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition("alpha", "Alpha", "Alpha faction.", TestContent.Requirements(), [], [FactionWorkKind.Hacking]),
                new FactionDefinition("beta", "Beta", "Beta faction.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "multi", "Multi", "Sold by two factions.", ["alpha", "beta"], 100m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d))),
                new AugmentationDefinition(
                    "repeat", "Repeat", "Sold by any faction.", [], 100m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)),
                    Repeatable: true)
            ]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Content = content });

        var catalog = engine.ExecuteQuery(new GetAugmentationCatalogQuery());

        Assert.Equal(["alpha", "beta"], Assert.Single(catalog.Offers, offer => offer.Id == "multi").SellerFactionIds);
        Assert.Empty(Assert.Single(catalog.Offers, offer => offer.Id == "repeat").SellerFactionIds);
    }

    [Fact]
    public void GetAugmentationCatalogQuery_QueuedAugmentations_PreviewsInstalledAfterInstallation()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition("lab", "Lab", "Test lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "boost", "Boost", "Single boost.", ["lab"], 100m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d))),
                new AugmentationDefinition(
                    "flux", "Flux", "Repeatable boost.", [], 100m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.05d)),
                    Repeatable: true)
            ]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Content = content });
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(10_000m, "test"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("boost"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("flux"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("flux"), Actor.Terminal);
        engine.Commit();

        var before = engine.ExecuteQuery(new GetAugmentationCatalogQuery());
        var install = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        engine.Commit();
        var after = engine.ExecuteQuery(new GetAugmentationCatalogQuery());

        Assert.Equal(1, before.InstalledAfterInstallation["boost"]);
        Assert.Equal(2, before.InstalledAfterInstallation["flux"]);
        Assert.True(install.IsSuccess);
        Assert.Equal(1, after.Installed.Single(item => item.Id == "boost").Level);
        Assert.Equal(2, after.Installed.Single(item => item.Id == "flux").Level);
        Assert.Equal(1, after.InstalledAfterInstallation["boost"]);
        Assert.Equal(2, after.InstalledAfterInstallation["flux"]);
    }

    [Fact]
    public void PurchaseAugmentationCommand_Eligible_ChargesMoneyQueuesAndEmitsEvent()
    {
        var engine = CreateEngineWithTestLabReputation();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal(
            new AugmentationPurchaseResult(GameContent.TestAugmentationId, GameContent.TestLabFactionId, 1_000m),
            result.Value);
        Assert.Equal(4_000m, publication.View.Player.Money);
        var purchased = Assert.IsType<AugmentationPurchased>(Assert.Single(publication.Events));
        Assert.Equal(GameContent.TestAugmentationId, purchased.AugmentationId);
        Assert.Equal(GameContent.TestLabFactionId, purchased.FactionId);
        Assert.Equal(1_000m, purchased.Price);
        var catalog = engine.ExecuteQuery(new GetAugmentationCatalogQuery());
        Assert.Equal([GameContent.TestAugmentationId], catalog.Queued);
        Assert.Empty(catalog.Installed);
        var offer = Assert.Single(catalog.Offers, item => item.Id == GameContent.TestAugmentationId);
        Assert.Equal(1, offer.QueuedCount);
        Assert.Equal(0, offer.InstalledLevel);
        Assert.Equal(AugmentationAvailability.AlreadyOwned, offer.Availability);
    }

    [Fact]
    public void PurchaseAugmentationCommand_Rejections_DoNotMutate()
    {
        var engine = CreateEngineWithTestLabReputation();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_500m, "test"), Actor.Terminal);
        engine.Commit();

        var unknown = engine.ExecuteCommand(new PurchaseAugmentationCommand("missing"), Actor.Terminal);
        var noSeller = engine.ExecuteCommand(new PurchaseAugmentationCommand("synaptic-bridge"), Actor.Terminal);
        var notMember = engine.ExecuteCommand(
            new PurchaseAugmentationCommand("synaptic-bridge", GameContent.GhostlineFactionId),
            Actor.Terminal);
        var notSold = engine.ExecuteCommand(
            new PurchaseAugmentationCommand("synaptic-bridge", GameContent.TestLabFactionId),
            Actor.Terminal);
        var bought = engine.ExecuteCommand(new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        var owned = engine.ExecuteCommand(new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("augmentation-not-found", unknown.RejectionCode);
        Assert.Equal("augmentation-no-seller", noSeller.RejectionCode);
        Assert.Equal("augmentation-faction-membership", notMember.RejectionCode);
        Assert.Equal("augmentation-not-sold-by-faction", notSold.RejectionCode);
        Assert.True(bought.IsSuccess);
        Assert.Equal("augmentation-already-owned", owned.RejectionCode);
        Assert.Equal(500m, publication.View.Player.Money);
        Assert.IsType<AugmentationPurchased>(Assert.Single(publication.Events));
    }

    [Fact]
    public void PurchaseAugmentationCommand_RequiresPrerequisiteInstalledOrQueued()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition("lab", "Lab", "Test lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "first", "First", "First augmentation.", ["lab"], 100m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d))),
                new AugmentationDefinition(
                    "second", "Second", "Second augmentation.", ["lab"], 200m, 0d, ["first"],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)))
            ]
        };
        var engine = TestGame.CreateEngine(TestSetup.Starter with { Content = content });
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m, "test"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        engine.Commit();

        var blocked = engine.ExecuteCommand(new PurchaseAugmentationCommand("second"), Actor.Terminal);
        var first = engine.ExecuteCommand(new PurchaseAugmentationCommand("first"), Actor.Terminal);
        var second = engine.ExecuteCommand(new PurchaseAugmentationCommand("second"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Equal("augmentation-prerequisites", blocked.RejectionCode);
        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(520m, publication.View.Player.Money);
        Assert.Equal(["first", "second"], engine.ExecuteQuery(new GetAugmentationCatalogQuery()).Queued);
    }

    [Fact]
    public void PurchaseAugmentationCommand_InsufficientFunds_IsRejectedWithoutMutation()
    {
        var engine = CreateEngineWithTestLabReputation();
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(999m, "test"), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("augmentation-insufficient-funds", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(999m, publication.View.Player.Money);
        Assert.Empty(engine.ExecuteQuery(new GetAugmentationCatalogQuery()).Queued);
    }

    [Fact]
    public void PurchaseAugmentationCommand_Repeatable_GrowsPriceAndReputationRequirement()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition("lab", "Lab", "Test lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "flux", "Flux", "Repeatable augmentation.", [], 100m, 10d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)),
                    Repeatable: true)
            ]
        };
        var setup = TestSetup.Starter with
        {
            Content = content,
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(10_000m, "test"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new StartFactionWorkCommand("lab"), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        TestGame.ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        engine.Commit();

        var first = engine.ExecuteCommand(new PurchaseAugmentationCommand("flux"), Actor.Terminal);
        var second = engine.ExecuteCommand(new PurchaseAugmentationCommand("flux"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(100m, first.Value!.Price);
        Assert.Equal(100m * 1.9m * 1.14m, second.Value!.Price);
        Assert.Equal(10_000m - 100m - 100m * 1.9m * 1.14m, publication.View.Player.Money);
        var catalog = engine.ExecuteQuery(new GetAugmentationCatalogQuery());
        Assert.Equal(["flux", "flux"], catalog.Queued);
        var offer = Assert.Single(catalog.Offers);
        Assert.Equal(2, offer.QueuedCount);
        Assert.Equal(10d * 1.14d * 1.14d, offer.ReputationRequired, 10);
    }

    [Fact]
    public void AugmentationModifiers_Calculate_CombinesInstalledEffectsMultiplicativelyAndIgnoresQueued()
    {
        var content = new GameContent
        {
            Augmentations =
            [
                new AugmentationDefinition(
                    "first", "First", "First.", ["lab"], 0m, 0d, [],
                    TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d))),
                new AugmentationDefinition(
                    "repeatable", "Repeatable", "Repeatable.", [], 0m, 0d, [],
                    TestContent.Effects(
                        (AugmentationModifier.HackingSkill, 1.2d),
                        (AugmentationModifier.HackingExperience, 1.5d)),
                    Repeatable: true)
            ]
        };
        var state = new AugmentationState();
        state.Restore(
            new SnapshotAugmentations(
                [
                    new SnapshotInstalledAugmentation("first", 1),
                    new SnapshotInstalledAugmentation("repeatable", 2),
                    new SnapshotInstalledAugmentation("unknown", 1)
                ],
                ["freshly-queued"],
                1));

        var modifiers = AugmentationModifiers.Calculate(content, state);

        Assert.Equal(1.1d * Math.Pow(1.2d, 2), modifiers.Get(AugmentationModifier.HackingSkill), 10);
        Assert.Equal(Math.Pow(1.5d, 2), modifiers.Get(AugmentationModifier.HackingExperience), 10);
        Assert.Equal(1d, modifiers.Get(AugmentationModifier.HackingChance));
        var queuedState = new AugmentationState();
        queuedState.Queue("first");
        Assert.Equal(1d, AugmentationModifiers.Calculate(content, queuedState).Get(AugmentationModifier.HackingSkill));
    }

    [Fact]
    public void HackingFormulas_ModifiersScaleChanceMoneySpeedAndExperience()
    {
        var balance = TestBalance.Default;
        var server = new ServerState(new ServerDefinition(new ServerId(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001")), "target", 1_000m, 1_000m, 1d, 3d, 3d, 1, 10d, 4d));
        var baseChance = HackingFormulas.CalculateHackChance(5, 3d, 1, balance);
        var baseAmount = HackingFormulas.CalculateHackAmount(5, server, 1, balance);
        var baseDuration = HackingFormulas.CalculateHackDuration(5, server, balance);
        var baseExperience = HackingFormulas.CalculateHackExperience(3d, 1, balance);

        Assert.Equal(Math.Min(1d, baseChance * 1.5d), HackingFormulas.CalculateHackChance(5, 3d, 1, balance, 1.5d));
        Assert.True(HackingFormulas.CalculateHackAmount(5, server, 1, balance, 1.5d) >= baseAmount);
        Assert.InRange(
            (HackingFormulas.CalculateHackDuration(5, server, balance, 2d) - baseDuration / 2d).Ticks,
            -1,
            1);
        Assert.Equal(baseExperience * 2d, HackingFormulas.CalculateHackExperience(3d, 1, balance, 2d));
    }

    [Fact]
    public void InstallAugmentationsCommand_WithoutQueuedAugmentations_IsRejectedWithoutMutation()
    {
        var engine = TestGame.CreateEngine();
        var before = engine.Current;

        var result = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.False(result.IsSuccess);
        Assert.Equal("no-queued-augmentations", result.RejectionCode);
        Assert.Empty(publication.Events);
        Assert.Equal(before.Player, publication.View.Player);
    }

    [Fact]
    public void InstallAugmentationsCommand_InstallsQueueResetsRunAndCarriesPermanentProgress()
    {
        var setup = TestSetup.Starter with
        {
            RandomSeed = 42,
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Focused),
            Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("keep.txt", "keep"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new MakeDirectoryCommand("notes2"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("notes2/a.txt", "alpha"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new WriteFileCommand("drop.txt", "drop"), Actor.Terminal);
        TestGame.ExecuteSuccess(
            engine,
            new ApplyRuleCommand(
                TestRuleIds.ReadHardwareAdvertId,
                new FileRead(GameContent.HardwareAdvertHostname, GameContent.HardwareAdvertPath)),
            Actor.System);
        TestGame.ExecuteSuccess(engine, new MarkNarrativeSeenCommand(1), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new SetSimulationSpeedCommand(2), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new SetPausedCommand(true), Actor.Terminal);
        engine.Commit();

        var before = engine.ExecuteQuery(new GetFactionsQuery());
        Assert.Equal(1_000d, Assert.Single(before.Factions, faction => faction.Id == GameContent.TestLabFactionId).Reputation, 6);

        var result = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Equal([GameContent.TestAugmentationId], result.Value!.Installed);
        Assert.Equal(1, result.Value.InstallCount);
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var installed = Assert.IsType<AugmentationInstalled>(gameEvent);
                Assert.Equal(GameContent.TestAugmentationId, installed.AugmentationId);
                Assert.Equal(1, installed.Level);
            },
            gameEvent =>
            {
                var prestige = Assert.IsType<PrestigeCompleted>(gameEvent);
                Assert.Equal(1, prestige.InstallCount);
            },
            gameEvent =>
            {
                var invited = Assert.IsType<FactionInvited>(gameEvent);
                Assert.Equal(GameContent.TestLabFactionId, invited.FactionId);
            });

        Assert.Equal(0m, publication.View.Player.Money);
        Assert.Equal(0d, publication.View.Player.HackingExperience);
        Assert.Equal("home", publication.View.Player.CurrentServer);
        Assert.Equal(string.Empty, publication.View.Player.CurrentDirectory);
        Assert.Null(publication.View.Activity);
        Assert.Empty(publication.View.Operations.Active);
        Assert.Equal(2d, engine.Clock.Speed);
        Assert.True(engine.Clock.IsPaused);

        var catalog = engine.ExecuteQuery(new GetAugmentationCatalogQuery());
        Assert.Empty(catalog.Queued);
        Assert.Equal([new InstalledAugmentationQueryResult(GameContent.TestAugmentationId, 1)], catalog.Installed);
        Assert.Equal(1, catalog.InstallCount);

        var factions = engine.ExecuteQuery(new GetFactionsQuery());
        var testLab = Assert.Single(factions.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.True(testLab.IsInvited);
        Assert.False(testLab.IsJoined);
        Assert.Equal(0d, testLab.Reputation);
        Assert.Equal(1d, testLab.Favor);
        Assert.False(Assert.Single(factions.Factions, faction => faction.Id == GameContent.GhostlineFactionId).IsInvited);

        Assert.Equal("keep", engine.ExecuteQuery(new GetFileContentQuery("home", "keep.txt"))!.Content);
        Assert.Equal("alpha", engine.ExecuteQuery(new GetFileContentQuery("home", "notes2/a.txt"))!.Content);
        Assert.Null(engine.ExecuteQuery(new GetFileContentQuery("n00dles", "drop.txt")));
        Assert.NotNull(engine.ExecuteQuery(new GetFileContentQuery("home", "readme.txt")));

        var narrative = Assert.Single(publication.View.Narrative.Entries);
        Assert.Equal(GameContent.HardwareAdvertEntryId, narrative.DefinitionId);
        Assert.True(narrative.Seen);
        Assert.Contains(UnlockIds.HardwareCommand, publication.View.Unlocks.Unlocked);
    }

    [Fact]
    public void InstallAugmentationsCommand_InstalledModifiersAffectLevelDurationAndStudyExperience()
    {
        var content = new GameContent
        {
            Factions =
            [
                new FactionDefinition("lab", "Lab", "Test lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
            ],
            Augmentations =
            [
                new AugmentationDefinition(
                    "boost", "Boost", "Boost augmentation.", ["lab"], 0m, 0d, [],
                    TestContent.Effects(
                        (AugmentationModifier.HackingSkill, 2d),
                        (AugmentationModifier.HackingExperience, 2d),
                        (AugmentationModifier.HackingSpeed, 2d)),
                    Repeatable: false)
            ],
            Facilities =
            [
                new FacilityDefinition("school", "School", FacilityKind.University, 1d, 1m)
            ],
            Courses =
            [
                new CourseDefinition("course", "Course", FacilityKind.University, 0m, TestContent.HackingRates(1d))
            ]
        };
        var startingExperience = HackingFormulas.CalculateExperienceForLevel(5, TestBalance.Default);
        var setup = TestSetup.Starter with
        {
            Content = content,
            StartingHackingExperience = startingExperience
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand("lab"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand("boost"), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        var baselineHack = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        Assert.True(baselineHack.IsSuccess);
        engine.Commit();

        var installed = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        Assert.True(installed.IsSuccess);
        var publication = engine.Commit();

        var expectedLevel = HackingFormulas.CalculateLevel(startingExperience, TestBalance.Default, 2d);
        Assert.Equal(expectedLevel, publication.View.Player.HackingLevel);
        Assert.True(publication.View.Player.HackingLevel > 5);
        var study = engine.ExecuteQuery(new GetActivityCatalogQuery());
        Assert.Equal(2d, Assert.Single(Assert.Single(study.Courses).Offers).ExperiencePerSecond.GetValueOrDefault("hacking"), 6);

        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        var boostedHack = engine.ExecuteCommand(new HackCommand(), Actor.Terminal);
        Assert.True(boostedHack.IsSuccess);
        Assert.True(boostedHack.Value!.Duration < baselineHack.Value!.Duration);
        var expectedDuration = HackingFormulas.CalculateHackDuration(
            expectedLevel,
            new ServerState(new ServerDefinition(TestSetup.N00dlesId, "n00dles", 25_000m, 50_000m, 2d, 3d, 3d, 1, 28d, 4d)),
            TestBalance.Default,
            2d);
        Assert.Equal(expectedDuration, boostedHack.Value.Duration);

        var targetLevel = expectedLevel + 3;
        var setLevel = engine.ExecuteCommand(new SetHackingLevelCommand(targetLevel), Actor.Ui);
        var setPublication = engine.Commit();
        Assert.True(setLevel.IsSuccess);
        Assert.Equal(targetLevel, setPublication.View.Player.HackingLevel);
        Assert.Equal(
            HackingFormulas.CalculateExperienceForLevel(targetLevel, TestBalance.Default, 2d) + 1d,
            setPublication.View.Player.HackingExperience);
    }

    [Fact]
    public async Task GameRuntime_MoneyEarnedWithRuleService_InvitesEligibleFactionOffLoop()
    {
        var fakeTime = new FakeTimeProvider();
        var setup = TestSetup.Starter with
        {
            StartingHackingExperience = HackingFormulas.CalculateExperienceForLevel(3, TestBalance.Default),
            RandomSeed = 0
        };
        using var runtime = new GameRuntime(
            setup,
            new GameLoopOptions
            {
                FixedStep = TimeSpan.FromMilliseconds(50),
                MaxStepsPerIteration = 256,
                MaxBatchSize = 32
            },
            fakeTime,
            TaskPoolScheduler.Default);
        var invited = new TaskCompletionSource<FactionInvited>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subscription = runtime.Events.Subscribe(gameEvent =>
        {
            if (gameEvent is FactionInvited factionInvited &&
                factionInvited.FactionId == GameContent.GhostlineFactionId)
            {
                invited.TrySetResult(factionInvited);
            }
        });

        var earned = await runtime.SendAsync(new EarnMoneyCommand(5_000m, "test"), Actor.Terminal, TestCancellation);
        Assert.True(earned.IsSuccess, earned.Message);

        var inviteEvent = await invited.Task.WaitAsync(TimeSpan.FromSeconds(5), TestCancellation);
        Assert.Equal(GameContent.GhostlineFactionId, inviteEvent.FactionId);
        var view = await runtime.QueryAsync(new GetFactionsQuery(), TestCancellation);
        Assert.True(Assert.Single(view.Factions, faction => faction.Id == GameContent.GhostlineFactionId).IsInvited);
    }

    [Fact]
    public void InstallAugmentationsCommand_ActiveOperation_EmitsOperationCanceledBeforeInstallEvents()
    {
        var setup = TestSetup.Starter with
        {
            Balance = TestBalance.Default with
            {
                FactionWorkReputationPerSecond = 20_000d,
                FactionReputationSkillDivisor = 1d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new StartFactionWorkCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        TestGame.ExecuteSuccess(engine, new StopActivityCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ScanCommand(), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new ConnectCommand("n00dles"), Actor.Terminal);
        var hack = TestGame.ExecuteSuccess(engine, new HackCommand(), Actor.Terminal);
        var scriptHack = TestGame.ExecuteSuccess(engine, new HackCommand(), Actor.Script("worker"));
        engine.Commit();

        var result = engine.ExecuteCommand(new InstallAugmentationsCommand(), Actor.Terminal);
        var publication = engine.Commit();

        Assert.True(result.IsSuccess);
        Assert.Collection(
            publication.Events,
            gameEvent =>
            {
                var canceled = Assert.IsType<OperationCanceled>(gameEvent);
                Assert.Equal(hack.OperationId, canceled.OperationId);
                Assert.Equal("n00dles", canceled.TargetHostname);
                Assert.Equal(Actor.Terminal, canceled.Owner);
            },
            gameEvent =>
            {
                var canceled = Assert.IsType<OperationCanceled>(gameEvent);
                Assert.Equal(scriptHack.OperationId, canceled.OperationId);
                Assert.Equal("n00dles", canceled.TargetHostname);
                Assert.Equal(Actor.Script("worker"), canceled.Owner);
            },
            gameEvent => Assert.IsType<AugmentationInstalled>(gameEvent),
            gameEvent => Assert.IsType<PrestigeCompleted>(gameEvent),
            gameEvent =>
            {
                var invited = Assert.IsType<FactionInvited>(gameEvent);
                Assert.Equal(GameContent.TestLabFactionId, invited.FactionId);
            });
        Assert.Empty(publication.View.Operations.Active);
    }

    [Fact]
    public void ChronicleState_ReplacePermanent_KeepsPermanentDataAndFreshRunUnlocks()
    {
        var source = new ChronicleState();
        source.Complete(Lifetime.Permanent, "rules.permanent");
        source.Complete(Lifetime.Run, "rules.run");
        source.Grant(Lifetime.Permanent, "unlocks.permanent");
        source.Grant(Lifetime.Run, "unlocks.run");
        source.AddEntry(Lifetime.Permanent, "entries.permanent", "Permanent entry.");
        var runEntry = source.AddEntry(Lifetime.Run, "entries.run", "Run entry.");
        Assert.Equal(2, runEntry.Id);
        var target = new ChronicleState();
        target.Grant(Lifetime.Run, "unlocks.initial");

        target.ReplacePermanent(source.CapturePermanent());

        Assert.True(target.IsCompleted(Lifetime.Permanent, "rules.permanent"));
        Assert.False(target.IsCompleted(Lifetime.Run, "rules.run"));
        Assert.True(target.IsUnlocked("unlocks.permanent"));
        Assert.True(target.IsUnlocked("unlocks.initial"));
        Assert.False(target.IsUnlocked("unlocks.run"));
        var entry = Assert.Single(target.Entries);
        Assert.Equal(Lifetime.Permanent, entry.Lifetime);
        Assert.Equal("Permanent entry.", entry.Text);
        var next = target.AddEntry(Lifetime.Run, "entries.next", "Next entry.");
        Assert.Equal(3, next.Id);
    }

    [Fact]
    public void GameSetup_FactionContentValidation_RejectsInvalidDefinitions()
    {
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Factions =
                [
                    new FactionDefinition("lab", "Lab", "Lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking]),
                    new FactionDefinition("LAB", "Lab 2", "Lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
                ]
            }
        }));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Factions =
                [
                    new FactionDefinition("lab", "Lab", "Lab.", TestContent.Requirements(), ["missing"], [FactionWorkKind.Hacking])
                ]
            }
        }));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Factions =
                [
                    new FactionDefinition("lab", "Lab", "Lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
                ],
                Augmentations =
                [
                    new AugmentationDefinition("aug", "Aug", "Aug.", ["missing"], 1m, 0d, [], TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)))
                ]
            }
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Factions =
                [
                    new FactionDefinition("lab", "Lab", "Lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
                ],
                Augmentations =
                [
                    new AugmentationDefinition("aug", "Aug", "Aug.", ["lab"], 1m, 0d, [], TestContent.Effects((AugmentationModifier.HackingSkill, 0d)))
                ]
            }
        }));
        Assert.Throws<ArgumentException>(() => TestGame.CreateEngine(TestSetup.Starter with
        {
            Content = new GameContent
            {
                Factions =
                [
                    new FactionDefinition("lab", "Lab", "Lab.", TestContent.Requirements(), [], [FactionWorkKind.Hacking])
                ],
                Augmentations =
                [
                    new AugmentationDefinition("aug", "Aug", "Aug.", [], 1m, 0d, [], TestContent.Effects((AugmentationModifier.HackingSkill, 1.1d)))
                ]
            }
        }));
    }
}

