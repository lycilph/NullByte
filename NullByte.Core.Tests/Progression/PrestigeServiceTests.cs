using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Formulas;
using NullByte.Core.Services;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Progression;

public sealed class PrestigeServiceTests
{
    private readonly ProgressionTestWorld world = new();

    /// <summary>A player who has played a while: joined alpha, bought "boost", and has things worth keeping or losing.</summary>
    private void PlayAWhile()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 1500);
        world.Player.AddMoney(50_000);
        world.Player.Skills.AddExperience(SkillKind.Strength, 777);
        world.State.Network.GetServer("n00dles").GrantRootAccess();
        world.State.Botnet.Restore([new BotnetNode(3, 2, 1)], totalEarned: 12);
        world.State.FileSystem.WriteFile("home", "scripts/mine.cx", "await nb.Hack();");
        world.State.FileSystem.WriteFile("n00dles", "left-behind.txt", "gone");
        Assert.True(world.Augmentations.Purchase("boost").Succeeded);
    }

    [Fact]
    public void There_is_nothing_to_install_until_an_augmentation_is_bought()
    {
        Assert.False(world.Prestige.CanInstall);
        Assert.Throws<InvalidOperationException>(() => world.Prestige.CreateNextState());

        PlayAWhile();

        Assert.True(world.Prestige.CanInstall);
    }

    [Fact]
    public void The_next_run_starts_over_with_the_shipped_world()
    {
        PlayAWhile();

        var next = world.Prestige.CreateNextState();

        Assert.Equal(1000, next.Player.Money);
        Assert.Equal(0, next.Player.Skills.GetExperience(SkillKind.Hacking));
        Assert.Equal(0, next.Player.Skills.GetExperience(SkillKind.Strength));
        Assert.False(next.Network.GetServer("n00dles").HasRootAccess);
        Assert.False(next.Network.GetServer("n00dles").HasBackdoor);
        Assert.Empty(next.Botnet.Nodes);
        Assert.Null(next.Activity.Current);
        Assert.Empty(next.Factions.Joined);
        Assert.Empty(next.Factions.Invited);
        Assert.Empty(next.Factions.Reputation);
        Assert.Empty(next.Employment.Jobs);
        Assert.DoesNotContain(next.FileSystem.ListFiles("n00dles"), file => file == "left-behind.txt");
    }

    [Fact]
    public void The_bought_augmentations_become_installed_and_the_queue_is_empty()
    {
        PlayAWhile();
        world.State.Augmentations.SetInstalled("gamma-only", 1);

        var next = world.Prestige.CreateNextState();

        Assert.Equal(1, next.Augmentations.GetInstalledLevel("boost"));
        Assert.Equal(1, next.Augmentations.GetInstalledLevel("gamma-only"));
        Assert.Empty(next.Augmentations.Queued);
        Assert.Equal(1, next.Augmentations.InstallCount);
    }

    [Fact]
    public void Repeatable_levels_add_up_across_installs()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 1000);
        world.Player.AddMoney(100_000);
        world.State.Augmentations.SetInstalled("flux", 2);
        world.Augmentations.Purchase("flux");
        world.Augmentations.Purchase("flux");

        var next = world.Prestige.CreateNextState();

        Assert.Equal(4, next.Augmentations.GetInstalledLevel("flux"));
    }

    [Fact]
    public void The_install_count_grows_with_every_install()
    {
        PlayAWhile();
        world.State.Augmentations.InstallCount = 3;

        Assert.Equal(4, world.Prestige.CreateNextState().Augmentations.InstallCount);
    }

    [Fact]
    public void Reputation_turns_into_favor_and_earlier_favor_is_kept()
    {
        PlayAWhile();                                                // 1500 reputation with alpha: 500 + 510 = two points
        world.State.Factions.SetFavor("alpha", 0);
        world.State.Factions.SetFavor("old-friend", 7);

        var next = world.Prestige.CreateNextState();

        Assert.Equal(2, next.Factions.GetFavor("alpha"));
        Assert.Equal(7, next.Factions.GetFavor("old-friend"));
        Assert.Equal(2, world.Prestige.GetFavorGains()["alpha"]);
    }

    [Fact]
    public void Favor_gain_continues_from_the_favor_already_earned()
    {
        PlayAWhile();
        world.State.Factions.SetFavor("alpha", 1);                    // the next point asks 510, then 520.2: 1500 gives two

        var next = world.Prestige.CreateNextState();

        Assert.Equal(3, next.Factions.GetFavor("alpha"));
    }

    [Fact]
    public void Too_little_reputation_gives_no_favor()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 499);
        world.Player.AddMoney(5000);
        world.State.Factions.AddReputation("alpha", 101);
        world.Augmentations.Purchase("boost");
        world.State.Factions.SetFavor("alpha", 0);

        // 600 reputation: one point (500), the 510 for the second is out of reach.
        Assert.Equal(1, world.Prestige.CreateNextState().Factions.GetFavor("alpha"));

        world.State.Factions.SetFavor("alpha", 0);
        var fresh = new ProgressionTestWorld();
        fresh.State.Factions.AddReputation("alpha", 499);
        Assert.Empty(fresh.Prestige.GetFavorGains());
    }

    [Fact]
    public void Home_files_and_directories_are_kept_but_nothing_else_is()
    {
        PlayAWhile();
        world.State.FileSystem.CreateDirectory("home", "empty-dir");

        var next = world.Prestige.CreateNextState();

        Assert.Contains("scripts/mine.cx", next.FileSystem.ListFiles("home"));
        Assert.True(next.FileSystem.TryReadFile("home", "scripts/mine.cx", out var content));
        Assert.Equal("await nb.Hack();", content);
        Assert.Contains("empty-dir", next.FileSystem.ListDirectories("home"));
        Assert.DoesNotContain("left-behind.txt", next.FileSystem.ListFiles("n00dles"));
    }

    [Fact]
    public void Owned_programs_are_kept()
    {
        PlayAWhile();
        world.State.Player.AddOwnedProgram("network-map");

        var next = world.Prestige.CreateNextState();

        Assert.True(next.Player.HasProgram("network-map"));
    }

    [Fact]
    public void File_times_are_kept()
    {
        PlayAWhile();
        Assert.True(world.State.FileSystem.TryGetFileTimes("home", "scripts/mine.cx", out var before));

        var next = world.Prestige.CreateNextState();

        Assert.True(next.FileSystem.TryGetFileTimes("home", "scripts/mine.cx", out var after));
        Assert.Equal(before.Created, after.Created);
        Assert.Equal(before.Modified, after.Modified);
    }

    [Fact]
    public void The_story_so_far_is_kept()
    {
        PlayAWhile();
        world.State.Narrative.Mode = NarrativeProgressionMode.Tutorial;
        world.State.Narrative.UnlockCapability("factions.inspect");
        world.State.Narrative.CompleteMilestone("tutorial.expansion.first-backdoor");
        world.State.Narrative.DeliverMessage("system.first-backdoor");
        world.State.Narrative.DiscoverDiscovery("some.discovery");
        world.State.Narrative.CompleteDialogue("some.scene");
        world.State.Narrative.RecordDialogueChoice("node", "reply");

        var next = world.Prestige.CreateNextState();

        Assert.Equal(NarrativeProgressionMode.Tutorial, next.Narrative.Mode);
        Assert.True(next.Narrative.HasCapability("factions.inspect"));
        Assert.Contains("tutorial.expansion.first-backdoor", next.Narrative.CompletedMilestones);
        Assert.Contains("system.first-backdoor", next.Narrative.DeliveredMessages);
        Assert.Contains("some.discovery", next.Narrative.DiscoveredDiscoveries);
        Assert.Contains("some.scene", next.Narrative.CompletedDialogues);
        Assert.True(next.Narrative.HasChosen("node", "reply"));
    }

    [Fact]
    public void Building_the_next_state_does_not_change_the_current_one()
    {
        PlayAWhile();
        var money = world.Player.Money;

        world.Prestige.CreateNextState();

        Assert.Equal(money, world.Player.Money, precision: 6);
        Assert.Equal(["boost"], world.State.Augmentations.Queued);
        Assert.False(world.State.Augmentations.IsInstalled("boost"));
        Assert.True(world.State.Factions.IsJoined("alpha"));
        Assert.Equal(1500, world.State.Factions.GetReputation("alpha"));
        Assert.True(world.State.Network.GetServer("n00dles").HasBackdoor);
        Assert.Equal(0, world.State.Factions.GetFavor("alpha"));
    }

    [Fact]
    public void A_custom_world_can_be_used_for_the_next_run()
    {
        PlayAWhile();
        NarrativeProgressionMode? requested = null;
        var service = new PrestigeService(world.State, world.Formulas.Progression, mode =>
        {
            requested = mode;

            return NullByte.Core.World.InitialGameStateFactory.Create(mode);
        });

        Assert.NotNull(service.CreateNextState());
        Assert.Equal(world.State.Narrative.Mode, requested);
    }

    [Fact]
    public void The_augmentations_installed_give_the_next_run_their_multipliers()
    {
        PlayAWhile();

        var next = world.Prestige.CreateNextState();
        var modifiers = PlayerModifiers.From(ProgressionTestWorld.AugmentationCatalog, next.Augmentations);
        var plain = new SkillFormulas(world.Balance);
        var boosted = new SkillFormulas(world.Balance, modifiers);

        Assert.Equal(1.5, modifiers.Get(ModifierKind.HackingSkill), precision: 9);
        Assert.True(boosted.CalculateLevel(SkillKind.Hacking, 10_000) > plain.CalculateLevel(SkillKind.Hacking, 10_000));
    }
}
