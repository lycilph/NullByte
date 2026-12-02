using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Persistence;
using NullByte.Core.Services;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Progression;

public sealed class ProgressionPersistenceTests
{
    private static readonly SaveGameSerializer Serializer = new();
    private static readonly DateTimeOffset SavedAt = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly ProgressionTestWorld world = new();

    private SaveGame Capture() => SaveGameMapper.Capture(world.State, TimeSpan.FromMinutes(5), [], SavedAt);

    private static RestoredGame Restore(SaveGame save, FactionCatalog? factions = null)
        => SaveGameMapper.Restore(Serializer.Deserialize(Serializer.Serialize(save)), ActivityTestWorld.Catalog, factions ?? ProgressionTestWorld.FactionCatalog);

    [Fact]
    public void Factions_and_augmentations_survive_a_save_and_load()
    {
        world.JoinAlpha();
        world.Factions.UpdateInvitations();                                 // gamma and delta may have invited as well
        world.State.Factions.AddReputation("alpha", 321.5);
        world.State.Factions.SetFavor("alpha", 12);
        world.State.Factions.SetFavor("old-friend", 3);
        world.State.Augmentations.SetInstalled("boost", 1);
        world.State.Augmentations.SetInstalled("flux", 4);
        world.State.Augmentations.InstallCount = 5;
        world.State.Augmentations.RestoreQueued(["gamma-only", "flux", "flux"]);

        var restored = Restore(Capture()).State;

        Assert.Equal(world.State.Factions.Joined.Order(), restored.Factions.Joined.Order());
        Assert.Equal(world.State.Factions.Invited.Order(), restored.Factions.Invited.Order());
        Assert.Equal(321.5, restored.Factions.GetReputation("alpha"));
        Assert.Equal(12, restored.Factions.GetFavor("alpha"));
        Assert.Equal(3, restored.Factions.GetFavor("old-friend"));
        Assert.Equal(1, restored.Augmentations.GetInstalledLevel("boost"));
        Assert.Equal(4, restored.Augmentations.GetInstalledLevel("flux"));
        Assert.Equal(["gamma-only", "flux", "flux"], restored.Augmentations.Queued);
        Assert.Equal(5, restored.Augmentations.InstallCount);
    }

    [Fact]
    public void Saving_twice_gives_the_same_file()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 10);
        world.State.Augmentations.Queue("boost");

        var first = Serializer.Serialize(Capture());
        var restored = Restore(Capture()).State;
        var second = Serializer.Serialize(SaveGameMapper.Capture(restored, TimeSpan.FromMinutes(5), [], SavedAt));

        Assert.Equal(first, second);
    }

    [Fact]
    public void Faction_work_resumes_in_the_background_with_its_progress()
    {
        world.JoinAlpha();
        world.State.Factions.SetFavor("alpha", 20);
        var work = (FactionWorkActivity)world.Factions.StartWork("alpha", FactionWorkKind.Field).Activity!;
        world.ActivitySystem.Update(TimeSpan.FromSeconds(30));

        var restored = Restore(Capture());

        var resumed = Assert.IsType<FactionWorkActivity>(restored.State.Activity.Current);
        Assert.Equal("alpha", resumed.Faction.Name);
        Assert.Equal(FactionWorkKind.Field, resumed.Kind);
        Assert.Equal(20, resumed.Favor);
        Assert.Equal(ActivityMode.Background, resumed.Mode);
        Assert.Equal(work.ReputationGained, resumed.ReputationGained, precision: 9);
        Assert.Equal(TimeSpan.FromSeconds(30), resumed.Elapsed);
        Assert.Empty(restored.Warnings);
        Assert.Same(ProgressionTestWorld.FactionCatalog, restored.FactionCatalog);
    }

    [Fact]
    public void Faction_work_is_saved_as_faction_work_only()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Hacking);

        var activity = Capture().Activity!;

        Assert.NotNull(activity.Faction);
        Assert.Null(activity.Class);
        Assert.Null(activity.Job);
        Assert.Null(activity.Crime);
        Assert.Equal("hacking", activity.Faction!.Kind);
    }

    [Fact]
    public void Work_for_a_faction_the_game_no_longer_has_is_left_out_with_a_warning()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Hacking);
        var save = Capture();

        var restored = Restore(save, new FactionCatalog([]));

        Assert.Null(restored.State.Activity.Current);
        Assert.Contains(restored.Warnings, warning => warning.Contains("alpha"));
        Assert.True(restored.State.Factions.IsJoined("alpha"));              // the player's standing is kept
    }

    [Fact]
    public void Work_of_a_kind_the_faction_no_longer_offers_is_left_out_with_a_warning()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Field);
        var save = Capture();
        var changed = new FactionCatalog(ProgressionTestWorld.FactionCatalog.Factions
            .Select(f => f.Name == "alpha" ? f with { WorkKinds = [FactionWorkKind.Hacking] } : f));

        var restored = Restore(save, changed);

        Assert.Null(restored.State.Activity.Current);
        Assert.Contains(restored.Warnings, warning => warning.Contains("field"));
    }

    [Fact]
    public void Faction_work_for_a_faction_that_is_not_joined_is_a_damaged_save()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Hacking);
        var save = Capture() with { Factions = Capture().Factions with { Joined = [] } };

        Assert.Throws<SaveFormatException>(() => Restore(save));
    }

    [Fact]
    public void An_unknown_kind_of_work_is_a_damaged_save()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Hacking);
        var save = Capture();
        save = save with { Activity = save.Activity! with { Faction = new FactionActivitySave { Faction = "alpha", Kind = "napping" } } };

        Assert.Throws<SaveFormatException>(() => Restore(save));
    }

    [Fact]
    public void An_activity_must_be_exactly_one_thing_including_faction_work()
    {
        world.JoinAlpha();
        world.Factions.StartWork("alpha", FactionWorkKind.Hacking);
        var save = Capture();
        save = save with { Activity = save.Activity! with { Crime = new CrimeActivitySave { Crime = "sure-thing", Repeat = true, CycleSeconds = 0 } } };

        Assert.Throws<SaveFormatException>(() => Restore(save));
    }

    [Fact]
    public void Standing_with_a_faction_the_game_no_longer_has_is_kept()
    {
        world.State.Factions.AddReputation("vanished", 40);
        world.State.Factions.SetFavor("vanished", 2);

        var restored = Restore(Capture(), new FactionCatalog([])).State;

        Assert.Equal(40, restored.Factions.GetReputation("vanished"));
        Assert.Equal(2, restored.Factions.GetFavor("vanished"));
    }

    [Theory]
    [InlineData("joined-twice")]
    [InlineData("invited-and-joined")]
    [InlineData("reputation-twice")]
    [InlineData("favor-twice")]
    [InlineData("empty-name")]
    [InlineData("installed-twice")]
    [InlineData("installed-level-zero")]
    [InlineData("negative-installs")]
    [InlineData("empty-queued")]
    public void Contradictory_saves_are_rejected(string damage)
    {
        var save = Capture();

        save = damage switch
        {
            "joined-twice" => save with { Factions = save.Factions with { Joined = ["alpha", "ALPHA"] } },
            "invited-and-joined" => save with { Factions = save.Factions with { Joined = ["alpha"], Invited = ["alpha"] } },
            "reputation-twice" => save with { Factions = save.Factions with { Reputation = [new() { Faction = "alpha", Amount = 1 }, new() { Faction = "alpha", Amount = 2 }] } },
            "favor-twice" => save with { Factions = save.Factions with { Favor = [new() { Faction = "alpha", Amount = 1 }, new() { Faction = "alpha", Amount = 2 }] } },
            "empty-name" => save with { Factions = save.Factions with { Joined = [" "] } },
            "installed-twice" => save with { Augmentations = save.Augmentations with { Installed = [new() { Name = "boost", Level = 1 }, new() { Name = "boost", Level = 1 }] } },
            "installed-level-zero" => save with { Augmentations = save.Augmentations with { Installed = [new() { Name = "boost", Level = 0 }] } },
            "negative-installs" => save with { Augmentations = save.Augmentations with { InstallCount = -1 } },
            "empty-queued" => save with { Augmentations = save.Augmentations with { Queued = [""] } },
            _ => throw new ArgumentOutOfRangeException(nameof(damage))
        };

        Assert.Throws<SaveFormatException>(() => Restore(save));
    }

    [Fact]
    public void A_negative_amount_of_reputation_or_favor_is_rejected()
    {
        var save = Capture();

        Assert.Throws<SaveFormatException>(() => Restore(save with { Factions = save.Factions with { Reputation = [new() { Faction = "alpha", Amount = -1 }] } }));
        Assert.Throws<SaveFormatException>(() => Restore(save with { Factions = save.Factions with { Favor = [new() { Faction = "alpha", Amount = -3 }] } }));
    }

    [Fact]
    public void A_save_without_the_new_sections_is_not_a_current_save()
    {
        var json = Serializer.Serialize(Capture()).Replace("\"factions\"", "\"factionsGone\"");

        Assert.Throws<SaveFormatException>(() => Serializer.Deserialize(json));
    }
}
