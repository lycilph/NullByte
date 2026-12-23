using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Augmentations;
using NullByte.Core.Gameplay.Economy;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Persistence;
using NullByte.Core.Runtime;
using NullByte.Core.Tests.Infrastructure;
using NullByte.Core.Views;

namespace NullByte.Core.Tests;

public sealed class FactionAugmentationPersistenceTests
{
    private static TResult ExecuteSuccess<TResult>(GameEngine engine, ICommand<TResult> command, Actor actor)
    {
        var result = engine.ExecuteCommand(command, actor);
        Assert.True(result.IsSuccess, result.Message);
        return result.Value!;
    }

    private static GameSetup CreateSetup() => TestSetup.Starter with
    {
        RandomSeed = 42,
        Balance = TestBalance.Default with
        {
            FactionWorkReputationPerSecond = 20_000d,
            FactionReputationSkillDivisor = 1d
        }
    };

    [Fact]
    public void GameSnapshot_CapturesAndRestoresFactionsAugmentationsAndFactionWorkActivity()
    {
        var setup = CreateSetup();
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        ExecuteSuccess(original, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(
            original,
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Background),
            Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, 1);
        ExecuteSuccess(original, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, 1);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());

        Assert.Equal(GameSnapshot.CurrentVersion, snapshot.Version);
        var savedFaction = Assert.Single(snapshot.Factions.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.True(savedFaction.IsJoined);
        Assert.False(savedFaction.IsInvited);
        Assert.Equal(1_600d, savedFaction.Reputation, 6);
        Assert.Equal(0d, savedFaction.Favor);
        Assert.Equal([GameContent.TestAugmentationId], snapshot.Augmentations.Queued);
        Assert.Empty(snapshot.Augmentations.Installed);
        Assert.Equal(0, snapshot.Augmentations.InstallCount);
        var savedActivity = Assert.IsType<SnapshotActivity>(snapshot.Activity);
        Assert.Equal(ActivityKind.FactionWork, savedActivity.Kind);
        Assert.Equal(GameContent.TestLabFactionId, savedActivity.FactionId);
        Assert.Equal(FactionWorkKind.Hacking, savedActivity.WorkKind);
        Assert.Equal(ActivityMode.Background, savedActivity.Mode);
        Assert.Equal(1_600d, savedActivity.FactionReputationGained, 6);

        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        var factions = restored.ExecuteQuery(new GetFactionsQuery());
        var testLab = Assert.Single(factions.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.True(testLab.IsJoined);
        Assert.Equal(1_600d, testLab.Reputation, 6);
        var catalog = restored.ExecuteQuery(new GetAugmentationCatalogQuery());
        Assert.Equal([GameContent.TestAugmentationId], catalog.Queued);
        Assert.Empty(catalog.Installed);
        Assert.Equal(original.Current.Activity, restored.Current.Activity);
        Assert.Equal(original.Current.Player, restored.Current.Player);

        TestGame.RunSteps(original, 1);
        TestGame.RunSteps(restored, 1);
        var originalPublication = original.Commit();
        var restoredPublication = restored.Commit();

        Assert.Equal(originalPublication.View.Activity, restoredPublication.View.Activity);
        Assert.Equal(originalPublication.View.Player, restoredPublication.View.Player);
        Assert.Equal(
            original.ExecuteQuery(new GetFactionsQuery()).Factions.Single(faction => faction.Id == GameContent.TestLabFactionId).Reputation,
            restored.ExecuteQuery(new GetFactionsQuery()).Factions.Single(faction => faction.Id == GameContent.TestLabFactionId).Reputation,
            6);
    }

    [Fact]
    public void GameSnapshot_CapturesAndRestoresInstalledAugmentationsAndFavor()
    {
        var setup = CreateSetup();
        var original = TestGame.CreateEngine(setup);
        ExecuteSuccess(original, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        ExecuteSuccess(original, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        ExecuteSuccess(
            original,
            new StartFactionWorkCommand(GameContent.TestLabFactionId, FactionWorkKind.Hacking, ActivityMode.Focused),
            Actor.Terminal);
        original.Commit();
        TestGame.RunSteps(original, 1);
        ExecuteSuccess(original, new PurchaseAugmentationCommand(GameContent.TestAugmentationId), Actor.Terminal);
        ExecuteSuccess(original, new InstallAugmentationsCommand(), Actor.Terminal);
        original.Commit();

        var snapshot = original.ExecuteQuery(new GetSaveSnapshotQuery());
        var restored = TestGame.CreateRestoredEngine(snapshot, setup);

        Assert.Equal(
            [new SnapshotInstalledAugmentation(GameContent.TestAugmentationId, 1)],
            snapshot.Augmentations.Installed);
        Assert.Equal(1, snapshot.Augmentations.InstallCount);
        var favor = Assert.Single(snapshot.Factions.Factions, faction => faction.Id == GameContent.TestLabFactionId);
        Assert.Equal(1d, favor.Favor);
        var catalog = restored.ExecuteQuery(new GetAugmentationCatalogQuery());
        Assert.Equal([new InstalledAugmentationView(GameContent.TestAugmentationId, 1)], catalog.Installed);
        Assert.Equal(1, catalog.InstallCount);
        var factions = restored.ExecuteQuery(new GetFactionsQuery());
        Assert.Equal(1d, Assert.Single(factions.Factions, faction => faction.Id == GameContent.TestLabFactionId).Favor);
    }

    [Theory]
    [InlineData("missing-factions")]
    [InlineData("missing-faction-entries")]
    [InlineData("unknown-faction")]
    [InlineData("duplicate-faction")]
    [InlineData("invited-and-joined")]
    [InlineData("missing-faction-entry")]
    [InlineData("negative-reputation")]
    [InlineData("negative-favor")]
    [InlineData("missing-augmentations")]
    [InlineData("missing-installed")]
    [InlineData("missing-queued")]
    [InlineData("negative-install-count")]
    [InlineData("unknown-installed")]
    [InlineData("duplicate-installed")]
    [InlineData("invalid-installed-level")]
    [InlineData("nonrepeatable-installed-level")]
    [InlineData("unknown-queued")]
    [InlineData("nonrepeatable-already-queued")]
    [InlineData("nonrepeatable-queued-twice")]
    public void GameSnapshot_InvalidFactionOrAugmentationState_IsRejected(string caseName)
    {
        var engine = TestGame.CreateEngine(CreateSetup());
        ExecuteSuccess(engine, new EarnMoneyCommand(5_000m, "test"), Actor.Terminal);
        ExecuteSuccess(engine, new JoinFactionCommand(GameContent.TestLabFactionId), Actor.Terminal);
        engine.Commit();
        var snapshot = engine.ExecuteQuery(new GetSaveSnapshotQuery());
        var validFaction = new SnapshotFaction(GameContent.TestLabFactionId, false, true, 0d, 0d);
        var invalid = caseName switch
        {
            "missing-factions" => snapshot with { Factions = null! },
            "missing-faction-entries" => snapshot with { Factions = new SnapshotFactions(default) },
            "unknown-faction" => snapshot with
            {
                Factions = snapshot.Factions with
                {
                    Factions = snapshot.Factions.Factions.SetItem(0, validFaction with { Id = "unknown" })
                }
            },
            "duplicate-faction" => snapshot with
            {
                Factions = snapshot.Factions with
                {
                    Factions = snapshot.Factions.Factions.SetItem(1, snapshot.Factions.Factions[0])
                }
            },
            "invited-and-joined" => snapshot with
            {
                Factions = snapshot.Factions with
                {
                    Factions = snapshot.Factions.Factions.SetItem(0, validFaction with { IsInvited = true })
                }
            },
            "missing-faction-entry" => snapshot with
            {
                Factions = new SnapshotFactions(snapshot.Factions.Factions.RemoveAt(0))
            },
            "negative-reputation" => snapshot with
            {
                Factions = snapshot.Factions with
                {
                    Factions = snapshot.Factions.Factions.SetItem(0, validFaction with { Reputation = -1d })
                }
            },
            "negative-favor" => snapshot with
            {
                Factions = snapshot.Factions with
                {
                    Factions = snapshot.Factions.Factions.SetItem(0, validFaction with { Favor = double.NaN })
                }
            },
            "missing-augmentations" => snapshot with { Augmentations = null! },
            "missing-installed" => snapshot with
            {
                Augmentations = snapshot.Augmentations with { Installed = default }
            },
            "missing-queued" => snapshot with
            {
                Augmentations = snapshot.Augmentations with { Queued = default }
            },
            "negative-install-count" => snapshot with
            {
                Augmentations = snapshot.Augmentations with { InstallCount = -1 }
            },
            "unknown-installed" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [new SnapshotInstalledAugmentation("unknown", 1)],
                    [],
                    0)
            },
            "duplicate-installed" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [
                        new SnapshotInstalledAugmentation(GameContent.NeurofluxGovernorAugmentationId, 1),
                        new SnapshotInstalledAugmentation(GameContent.NeurofluxGovernorAugmentationId, 1)
                    ],
                    [],
                    0)
            },
            "invalid-installed-level" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [new SnapshotInstalledAugmentation(GameContent.NeurofluxGovernorAugmentationId, 0)],
                    [],
                    0)
            },
            "nonrepeatable-installed-level" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [new SnapshotInstalledAugmentation(GameContent.TestAugmentationId, 2)],
                    [],
                    0)
            },
            "unknown-queued" => snapshot with
            {
                Augmentations = new SnapshotAugmentations([], ["unknown"], 0)
            },
            "nonrepeatable-already-queued" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [new SnapshotInstalledAugmentation(GameContent.TestAugmentationId, 1)],
                    [GameContent.TestAugmentationId],
                    0)
            },
            "nonrepeatable-queued-twice" => snapshot with
            {
                Augmentations = new SnapshotAugmentations(
                    [],
                    [GameContent.TestAugmentationId, GameContent.TestAugmentationId],
                    0)
            },
            _ => throw new ArgumentOutOfRangeException(nameof(caseName))
        };

        Assert.Throws<ArgumentException>(() => TestGame.CreateRestoredEngine(invalid, CreateSetup()));
    }
}
