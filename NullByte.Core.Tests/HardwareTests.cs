using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class HardwareTests
{
    private const string RunHardwareId = "run-upgrade";
    private const string PermanentHardwareId = "permanent-upgrade";
    private const string PrerequisiteHardwareId = "prerequisite-upgrade";

    private static ImmutableArray<UnlockDefinition> UnlocksWith(params string[] ids) =>
        [.. TestContent.Starter.Unlocks, .. ids.Select(id => new UnlockDefinition(id, id, id))];

    private static readonly GameContent HardwareContent = TestContent.Starter with
    {
        Unlocks = UnlocksWith("unlocks.run-upgrade", "unlocks.permanent-upgrade"),
        Hardware =
        [
            .. TestContent.Starter.Hardware,
            new HardwareDefinition(
                RunHardwareId,
                "Run Upgrade",
                "A temporary upgrade that lasts for the current run.",
                100m,
                HardwareOwnershipScope.Run,
                [],
                [
                    new GrantGameplayUnlockEffect("unlocks.run-upgrade"),
                    new UnlockPresentationEffect("presentation.run-upgrade")
                ]),
            new HardwareDefinition(
                PermanentHardwareId,
                "Permanent Upgrade",
                "A permanent upgrade with multiple effects.",
                200m,
                HardwareOwnershipScope.Permanent,
                [],
                [
                    new GrantGameplayUnlockEffect("unlocks.permanent-upgrade"),
                    new UnlockPresentationEffect("presentation.permanent-upgrade")
                ]),
            new HardwareDefinition(
                PrerequisiteHardwareId,
                "Prerequisite Upgrade",
                "Requires the permanent upgrade first.",
                300m,
                HardwareOwnershipScope.Permanent,
                [PermanentHardwareId],
                [new GrantGameplayUnlockEffect(UnlockIds.NetworkScan)])
        ]
    };

    private static GameSetup Setup() => TestSetup.Starter with
    {
        RandomSeed = 42,
        Mode = GameMode.Tutorial,
        Content = HardwareContent,
        InitialUnlocks = [UnlockIds.HardwareCommand],
        Balance = TestBalance.Default with
        {
            FactionWorkReputationPerSecond = 2_000d,
            FactionReputationSkillDivisor = 1d
        }
    };

    [Fact]
    public void GameContent_Starter_DefinesKestrelIxAsPermanentPremiumCyberdeck()
    {
        var hardware = TestContent.Starter.FindHardware(GameContent.KestrelIxHardwareId);

        Assert.NotNull(hardware);
        Assert.Equal("kestrel-ix", hardware!.Id);
        Assert.Equal("Kestrel-IX", hardware.Name);
        Assert.Equal(250_000m, hardware.Price);
        Assert.Equal(HardwareOwnershipScope.Permanent, hardware.OwnershipScope);
        Assert.Empty(hardware.Prerequisites);
        var effect = Assert.Single(hardware.Effects);
        var unlock = Assert.IsType<UnlockPresentationEffect>(effect);
        Assert.Equal(PresentationUnlockIds.EnhancedInterface, unlock.FeatureId);
        Assert.Equal("presentation.enhanced-interface", PresentationUnlockIds.EnhancedInterface);
    }

    [Fact]
    public void PurchaseHardware_BeforeUnlock_IsRejectedWithoutMutationOrEvents()
    {
        var setup = TestSetup.Starter with { RandomSeed = 42, Mode = GameMode.Tutorial, Content = HardwareContent };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(500m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new PurchaseHardwareCommand(PermanentHardwareId),
            Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("unlock-required", result.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(500m, publication.View.Player.Money);
        Assert.Empty(publication.View.Hardware!.OwnedHardwareIds);
    }

    [Fact]
    public void PurchaseHardware_Kestrel_WithInsufficientFunds_IsRejectedWithoutMutationOrEvents()
    {
        var engine = TestGame.CreateEngine(Setup());
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(249_999m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new PurchaseHardwareCommand(GameContent.KestrelIxHardwareId),
            Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("hardware-insufficient-funds", result.RejectionCode);
        Assert.Contains("250,000", result.Message, StringComparison.Ordinal);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(249_999m, publication.View.Player.Money);
        Assert.Empty(publication.View.Hardware!.OwnedHardwareIds);
        Assert.Empty(publication.View.Hardware.PresentationUnlockIds);
    }

    [Fact]
    public void PurchaseHardware_Kestrel_DeductsOnceAndDerivesPresentationUnlockWithoutGameplayUnlock()
    {
        var engine = TestGame.CreateEngine(Setup());
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(250_000m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new PurchaseHardwareCommand(" KESTREL-IX "),
            Actor.Terminal);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(GameContent.KestrelIxHardwareId, result.Value!.HardwareId);
        Assert.Equal(250_000m, result.Value.Price);
        Assert.Equal(HardwareOwnershipScope.Permanent, result.Value.OwnershipScope);
        var publication = engine.Commit();
        Assert.Equal(0m, publication.View.Player.Money);
        Assert.Equal([GameContent.KestrelIxHardwareId], publication.View.Hardware!.OwnedHardwareIds);
        Assert.Equal(
            [PresentationUnlockIds.EnhancedInterface],
            publication.View.Hardware.PresentationUnlockIds);
        Assert.Equal([UnlockIds.PlayerInspect, UnlockIds.HardwareCommand], publication.View.Unlocks.Unlocked);
        var hardwarePurchased = Assert.Single(publication.Events.OfType<HardwarePurchased>());
        Assert.Equal(GameContent.KestrelIxHardwareId, hardwarePurchased.HardwareId);
        Assert.Equal(250_000m, hardwarePurchased.Price);
        Assert.Equal(HardwareOwnershipScope.Permanent, hardwarePurchased.OwnershipScope);

        var again = engine.ExecuteCommand(
            new PurchaseHardwareCommand(GameContent.KestrelIxHardwareId),
            Actor.Terminal);
        Assert.False(again.IsSuccess);
        Assert.Equal("hardware-already-owned", again.RejectionCode);
        publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(0m, publication.View.Player.Money);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("missing-hardware")]
    public void PurchaseHardware_UnknownOrBlankId_IsRejectedWithoutMutationOrEvents(string hardwareId)
    {
        var engine = TestGame.CreateEngine(Setup());
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(new PurchaseHardwareCommand(hardwareId), Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("hardware-not-found", result.RejectionCode);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.Empty(publication.View.Hardware!.OwnedHardwareIds);
    }

    [Fact]
    public void GetHardwareCatalogQuery_ReportsAvailabilityOwnershipMetadataAndPrerequisites()
    {
        var engine = TestGame.CreateEngine(Setup());
        var initial = engine.ExecuteQuery(new GetHardwareCatalogQuery());
        var kestrel = Assert.Single(initial.Offers, offer => offer.Id == GameContent.KestrelIxHardwareId);
        Assert.Equal(HardwareAvailability.InsufficientFunds, kestrel.Availability);
        Assert.False(kestrel.IsOwned);
        Assert.Equal("Kestrel-IX", kestrel.Name);
        Assert.False(string.IsNullOrWhiteSpace(kestrel.Description));
        Assert.Equal(250_000m, kestrel.Price);
        Assert.Equal(HardwareOwnershipScope.Permanent, kestrel.OwnershipScope);
        Assert.Empty(kestrel.Prerequisites);
        Assert.IsType<UnlockPresentationEffect>(Assert.Single(kestrel.Effects));

        var prerequisite = Assert.Single(
            initial.Offers,
            offer => offer.Id == PrerequisiteHardwareId);
        Assert.Equal(HardwareAvailability.MissingPrerequisites, prerequisite.Availability);
        Assert.Equal([PermanentHardwareId], prerequisite.Prerequisites);

        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(300_000m), Actor.Terminal);
        engine.Commit();
        var affordable = engine.ExecuteQuery(new GetHardwareCatalogQuery());
        Assert.Equal(
            HardwareAvailability.Available,
            Assert.Single(affordable.Offers, offer => offer.Id == GameContent.KestrelIxHardwareId).Availability);
        Assert.Equal(
            HardwareAvailability.Available,
            Assert.Single(affordable.Offers, offer => offer.Id == PermanentHardwareId).Availability);
        Assert.Equal(
            HardwareAvailability.MissingPrerequisites,
            Assert.Single(affordable.Offers, offer => offer.Id == PrerequisiteHardwareId).Availability);

        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(PermanentHardwareId), Actor.Terminal);
        var purchased = engine.ExecuteQuery(new GetHardwareCatalogQuery());
        Assert.Equal(
            HardwareAvailability.AlreadyOwned,
            Assert.Single(purchased.Offers, offer => offer.Id == PermanentHardwareId).Availability);
        Assert.Equal(
            HardwareAvailability.Available,
            Assert.Single(purchased.Offers, offer => offer.Id == PrerequisiteHardwareId).Availability);
    }

    [Fact]
    public void PurchaseHardware_MissingPrerequisites_IsRejectedWithoutMutationOrEvents()
    {
        var engine = TestGame.CreateEngine(Setup());
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        engine.Commit();

        var result = engine.ExecuteCommand(
            new PurchaseHardwareCommand(PrerequisiteHardwareId),
            Actor.Terminal);

        Assert.False(result.IsSuccess);
        Assert.Equal("hardware-prerequisites", result.RejectionCode);
        Assert.Contains("Permanent Upgrade", result.Message, StringComparison.Ordinal);
        var publication = engine.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(1_000m, publication.View.Player.Money);
        Assert.Empty(publication.View.Hardware!.OwnedHardwareIds);
    }

    [Fact]
    public void PurchaseHardware_MultipleEffects_AppliesInDeclaredOrderAndGrantsScopeUnlocks()
    {
        var content = TestContent.Starter with
        {
            Unlocks = UnlocksWith("unlocks.first", "unlocks.second"),
            Hardware =
            [
                new HardwareDefinition(
                    "multi",
                    "Multi Effect",
                    "Applies several independent effects.",
                    50m,
                    HardwareOwnershipScope.Run,
                    [],
                    [
                        new GrantGameplayUnlockEffect("unlocks.first"),
                        new UnlockPresentationEffect("presentation.multi"),
                        new GrantGameplayUnlockEffect("unlocks.second")
                    ])
            ]
        };
        var setup = TestSetup.Starter with
        {
            RandomSeed = 42,
            Mode = GameMode.Tutorial,
            Content = content,
            InitialUnlocks = [UnlockIds.HardwareCommand]
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(50m), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand("multi"), Actor.Terminal);
        var publication = engine.Commit();

        Assert.IsType<HardwarePurchased>(publication.Events[0]);
        Assert.Collection(
            publication.Events.OfType<UnlockGranted>().ToArray(),
            gameEvent =>
            {
                Assert.Equal("unlocks.first", gameEvent.UnlockId);
                Assert.Equal(Lifetime.Run, gameEvent.Lifetime);
            },
            gameEvent =>
            {
                Assert.Equal("unlocks.second", gameEvent.UnlockId);
                Assert.Equal(Lifetime.Run, gameEvent.Lifetime);
            });
        Assert.Equal(
            ["presentation.multi"],
            publication.View.Hardware!.PresentationUnlockIds);
        Assert.Equal(["multi"], publication.View.Hardware.OwnedHardwareIds);
        Assert.Equal(
            [UnlockIds.PlayerInspect, "unlocks.first", UnlockIds.HardwareCommand, "unlocks.second"],
            publication.View.Unlocks.Unlocked);
    }

    [Fact]
    public void PurchaseHardware_GrantAlreadyHeldUnlock_AddsToScopeWithoutDuplicateEventOrState()
    {
        const string grantHardwareId = "grant-already";
        const string unlockId = "unlocks.already";
        var content = TestContent.Starter with
        {
            Unlocks = UnlocksWith(unlockId),
            Hardware =
            [
                new HardwareDefinition(
                    grantHardwareId,
                    "Grant Already",
                    "Grants an unlock already held in another scope.",
                    10m,
                    HardwareOwnershipScope.Permanent,
                    [],
                    [new GrantGameplayUnlockEffect(unlockId)])
            ]
        };
        var setup = TestSetup.Starter with
        {
            RandomSeed = 42,
            Mode = GameMode.Tutorial,
            Content = content,
            InitialUnlocks = [UnlockIds.HardwareCommand, unlockId]
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(10m), Actor.Terminal);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(grantHardwareId), Actor.Terminal);
        var publication = engine.Commit();

        Assert.Single(publication.Events.OfType<HardwarePurchased>());
        Assert.Empty(publication.Events.OfType<UnlockGranted>());
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal([unlockId], snapshot.Chronicle.PermanentUnlocks);
        Assert.Equal([UnlockIds.PlayerInspect, unlockId, UnlockIds.HardwareCommand], snapshot.Chronicle.RunUnlocks);
        Assert.Equal([UnlockIds.PlayerInspect, unlockId, UnlockIds.HardwareCommand], publication.View.Unlocks.Unlocked);
    }

    [Fact]
    public void Prestige_CarriesPermanentHardwareAndUnlocksAndClearsRunHardwareAndRunUnlocks()
    {
        var engine = TestGame.CreateEngine(Setup());
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(5_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(PermanentHardwareId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(RunHardwareId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.System);
        TestGame.ExecuteSuccess(
            engine,
            new StartFactionWorkCommand(
                GameContent.TestLabFactionId,
                FactionWorkKind.Hacking,
                ActivityMode.Background),
            Actor.System);
        engine.Commit();
        TestGame.RunSteps(engine, 1);
        engine.Commit();
        TestGame.ExecuteSuccess(engine, new StopActivityCommand(), Actor.System);
        TestGame.ExecuteSuccess(engine, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.System);
        engine.Commit();

        TestGame.ExecuteSuccess(engine, new InstallAugmentationsCommand(), Actor.System);
        var publication = engine.Commit();

        Assert.Equal([PermanentHardwareId], publication.View.Hardware!.OwnedHardwareIds);
        Assert.Equal(
            ["presentation.permanent-upgrade"],
            publication.View.Hardware.PresentationUnlockIds);
        Assert.Equal(
            [UnlockIds.PlayerInspect, UnlockIds.HardwareCommand, "unlocks.permanent-upgrade"],
            publication.View.Unlocks.Unlocked);

        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal([PermanentHardwareId], snapshot.Hardware.PermanentOwned);
        Assert.Empty(snapshot.Hardware.RunOwned);
    }

    [Fact]
    public void GameSnapshot_RoundTripsPermanentAndRunHardwareWithoutReapplyingEffects()
    {
        var setup = Setup();
        var original = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(original, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new PurchaseHardwareCommand(PermanentHardwareId), Actor.Terminal);
        TestGame.ExecuteSuccess(original, new PurchaseHardwareCommand(RunHardwareId), Actor.Terminal);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        Assert.Equal(15, snapshot.Version);
        Assert.Equal([PermanentHardwareId], snapshot.Hardware.PermanentOwned);
        Assert.Equal([RunHardwareId], snapshot.Hardware.RunOwned);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);
        var publication = restored.Commit();
        Assert.Empty(publication.Events);
        Assert.Equal(
            [PermanentHardwareId, RunHardwareId],
            publication.View.Hardware!.OwnedHardwareIds);
        Assert.Equal(
            ["presentation.permanent-upgrade", "presentation.run-upgrade"],
            publication.View.Hardware.PresentationUnlockIds);
        Assert.Equal(
            [UnlockIds.PlayerInspect, UnlockIds.HardwareCommand, "unlocks.permanent-upgrade", "unlocks.run-upgrade"],
            publication.View.Unlocks.Unlocked);
        var restoredSnapshot = restored.ExecuteQuery(new GetSaveSnapshotQuery());
        Assert.Equal(snapshot.Hardware.PermanentOwned.ToArray(), restoredSnapshot.Hardware.PermanentOwned.ToArray());
        Assert.Equal(snapshot.Hardware.RunOwned.ToArray(), restoredSnapshot.Hardware.RunOwned.ToArray());

        var purchaseAgain = restored.ExecuteCommand(new PurchaseHardwareCommand(RunHardwareId), Actor.Terminal);
        Assert.False(purchaseAgain.IsSuccess);
        Assert.Equal("hardware-already-owned", purchaseAgain.RejectionCode);
    }

    [Theory]
    [InlineData("missing-hardware")]
    [InlineData("missing-permanent-collection")]
    [InlineData("missing-run-collection")]
    [InlineData("blank-id")]
    [InlineData("duplicate-permanent")]
    [InlineData("duplicate-run")]
    [InlineData("unknown-id")]
    [InlineData("wrong-permanent-scope")]
    [InlineData("wrong-run-scope")]
    public void GameSnapshot_InvalidHardwareState_IsRejected(string caseName)
    {
        var setup = Setup();
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(1_000m), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(PermanentHardwareId), Actor.Terminal);
        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(RunHardwareId), Actor.Terminal);
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        var invalid = caseName switch
        {
            "missing-hardware" => snapshot with { Hardware = null! },
            "missing-permanent-collection" => snapshot with
            {
                Hardware = snapshot.Hardware with { PermanentOwned = default }
            },
            "missing-run-collection" => snapshot with
            {
                Hardware = snapshot.Hardware with { RunOwned = default }
            },
            "blank-id" => snapshot with
            {
                Hardware = new SnapshotHardware([PermanentHardwareId, " "], [RunHardwareId])
            },
            "duplicate-permanent" => snapshot with
            {
                Hardware = new SnapshotHardware([PermanentHardwareId, PermanentHardwareId], [RunHardwareId])
            },
            "duplicate-run" => snapshot with
            {
                Hardware = new SnapshotHardware([PermanentHardwareId], [RunHardwareId, RunHardwareId])
            },
            "unknown-id" => snapshot with
            {
                Hardware = new SnapshotHardware([PermanentHardwareId, "unknown"], [RunHardwareId])
            },
            "wrong-permanent-scope" => snapshot with
            {
                Hardware = new SnapshotHardware([RunHardwareId], [])
            },
            "wrong-run-scope" => snapshot with
            {
                Hardware = new SnapshotHardware([PermanentHardwareId], [PermanentHardwareId])
            },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid, setup));
    }

    [Fact]
    public void GameSnapshot_VersionFour_IsRejected()
    {
        var engine = TestGame.CreateEngine(Setup());
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Throws<NotSupportedException>(() =>
            TestGame.CreateRestoredEngine(snapshot with { Version = 4 }, Setup()));
    }

    public static TheoryData<string> InvalidHardwareContentCases => new()
    {
        "blank-id",
        "duplicate-id",
        "blank-name",
        "blank-description",
        "negative-price",
        "undefined-scope",
        "empty-effects",
        "null-effect",
        "blank-presentation-feature",
        "blank-gameplay-unlock",
        "unsupported-effect",
        "blank-prerequisite",
        "duplicate-prerequisite",
        "dangling-prerequisite",
        "self-prerequisite"
    };

    [Theory]
    [MemberData(nameof(InvalidHardwareContentCases))]
    public void GameContent_InvalidHardwareDefinition_IsRejected(string caseName)
    {
        var valid = new HardwareDefinition(
            "valid-id",
            "Valid",
            "A valid hardware definition.",
            10m,
            HardwareOwnershipScope.Permanent,
            [],
            [new UnlockPresentationEffect("presentation.valid")]);
        var definition = caseName switch
        {
            "blank-id" => valid with { Id = " " },
            "duplicate-id" => valid,
            "blank-name" => valid with { Name = " " },
            "blank-description" => valid with { Description = " " },
            "negative-price" => valid with { Price = -1m },
            "undefined-scope" => valid with { OwnershipScope = (HardwareOwnershipScope)99 },
            "empty-effects" => valid with { Effects = [] },
            "null-effect" => valid with { Effects = [null!] },
            "blank-presentation-feature" => valid with
            {
                Effects = [new UnlockPresentationEffect(" ")]
            },
            "blank-gameplay-unlock" => valid with
            {
                Effects = [new GrantGameplayUnlockEffect(" ")]
            },
            "unsupported-effect" => valid with { Effects = [new UnsupportedHardwareEffect()] },
            "blank-prerequisite" => valid with { Prerequisites = [" "] },
            "duplicate-prerequisite" => valid with { Prerequisites = ["valid-id", "VALID-ID"] },
            "dangling-prerequisite" => valid with { Prerequisites = ["missing-id"] },
            "self-prerequisite" => valid with { Prerequisites = ["valid-id"] },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        var hardware = caseName == "duplicate-id"
            ? new HardwareDefinition[] { definition, definition }
            : new[] { definition };
        var content = TestContent.Starter with { Hardware = [.. hardware] };
        var setup = TestSetup.Starter with { Content = content };

        Assert.ThrowsAny<ArgumentException>(() => TestGame.CreateEngine(setup));
    }

    [Fact]
    public void GetHardwareCatalogQuery_DefinitionWithDefaultPrerequisites_IsAvailableAndPurchasable()
    {
        const string defaultPrerequisiteHardwareId = "default-prerequisites";
        var content = TestContent.Starter with
        {
            Hardware =
            [
                new HardwareDefinition(
                    defaultPrerequisiteHardwareId,
                    "Default Prerequisites",
                    "A hardware definition using the default prerequisite collection.",
                    25m,
                    HardwareOwnershipScope.Run,
                    default,
                    [new UnlockPresentationEffect("presentation.default-prerequisites")])
            ]
        };
        var setup = TestSetup.Starter with
        {
            RandomSeed = 42,
            Mode = GameMode.Tutorial,
            Content = content,
            InitialUnlocks = [UnlockIds.HardwareCommand]
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new EarnMoneyCommand(25m), Actor.Terminal);
        engine.Commit();

        var catalog = engine.ExecuteQuery(new GetHardwareCatalogQuery());
        var offer = Assert.Single(catalog.Offers);
        Assert.Empty(offer.Prerequisites);
        Assert.Equal(HardwareAvailability.Available, offer.Availability);

        TestGame.ExecuteSuccess(engine, new PurchaseHardwareCommand(defaultPrerequisiteHardwareId), Actor.Terminal);
        var publication = engine.Commit();
        Assert.Equal([defaultPrerequisiteHardwareId], publication.View.Hardware!.OwnedHardwareIds);
    }

    private sealed record UnsupportedHardwareEffect : HardwareEffect;
}

