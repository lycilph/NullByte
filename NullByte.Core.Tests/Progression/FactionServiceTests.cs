using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Services;
using NullByte.Core.Systems;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Progression;

public sealed class FactionServiceTests
{
    private readonly ProgressionTestWorld world = new();

    private FactionService Factions => world.Factions;

    [Fact]
    public void A_faction_that_asks_for_nothing_invites_at_once()
    {
        var invited = Factions.UpdateInvitations();

        Assert.Contains("gamma", invited);
        Assert.True(Factions.State.IsInvited("gamma"));
    }

    [Fact]
    public void A_faction_invites_only_when_every_condition_holds()
    {
        world.GiveHackingLevel(10);
        Assert.DoesNotContain("alpha", Factions.UpdateInvitations());          // still no backdoor

        world.BackdoorN00dles();
        Assert.Contains("alpha", Factions.UpdateInvitations());
    }

    [Fact]
    public void The_requirement_status_says_which_conditions_are_met()
    {
        world.GiveHackingLevel(10);
        var alpha = ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "alpha");

        var status = Factions.GetRequirementStatus(alpha);

        Assert.Equal(2, status.Count);
        Assert.Equal(new FactionRequirementStatus("hacking level 10", true), status[0]);
        Assert.Equal(new FactionRequirementStatus("backdoor on n00dles", false), status[1]);
        Assert.False(Factions.MeetsRequirements(alpha));
    }

    [Fact]
    public void Money_and_installed_augmentations_count_as_requirements()
    {
        var beta = ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "beta");
        var delta = ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "delta");

        Assert.False(Factions.MeetsRequirements(beta));                         // $1000 of $5000
        world.Player.AddMoney(4000);
        Assert.True(Factions.MeetsRequirements(beta));

        Assert.False(Factions.MeetsRequirements(delta));
        world.State.Augmentations.SetInstalled("boost", 1);
        world.State.Augmentations.SetInstalled("gamma-only", 1);
        Assert.True(Factions.MeetsRequirements(delta));
    }

    [Fact]
    public void An_invitation_is_announced_once()
    {
        var announced = new List<string>();
        Factions.InvitationReceived += announced.Add;

        Factions.UpdateInvitations();
        Factions.UpdateInvitations();

        Assert.Equal(announced.Distinct().Count(), announced.Count);
        Assert.Contains("gamma", announced);
    }

    [Fact]
    public void A_faction_that_has_not_invited_cannot_be_joined()
    {
        var result = Factions.Join("alpha");

        Assert.False(result.Succeeded);
        Assert.Contains("has not invited", result.Message);
        Assert.False(Factions.State.IsJoined("alpha"));
    }

    [Fact]
    public void Joining_moves_the_faction_from_invited_to_joined_and_says_so()
    {
        string? joined = null;
        Factions.FactionJoined += name => joined = name;
        Factions.UpdateInvitations();

        var result = Factions.Join("GAMMA");

        Assert.True(result.Succeeded);
        Assert.Equal("gamma", joined);
        Assert.True(Factions.State.IsJoined("gamma"));
        Assert.False(Factions.State.IsInvited("gamma"));
        Assert.False(Factions.Join("gamma").Succeeded);                       // already a member
    }

    [Fact]
    public void An_unknown_faction_is_reported_with_the_ones_that_exist()
    {
        var result = Factions.Join("nobody");

        Assert.False(result.Succeeded);
        Assert.Contains("alpha", result.Message);
    }

    [Fact]
    public void Joining_a_faction_withdraws_the_invitations_of_its_enemies_and_closes_the_door_on_them()
    {
        world.GiveHackingLevel(10);
        world.BackdoorN00dles();
        world.Player.AddMoney(4000);
        Factions.UpdateInvitations();
        Assert.True(Factions.State.IsInvited("alpha"));
        Assert.True(Factions.State.IsInvited("beta"));

        Assert.True(Factions.Join("alpha").Succeeded);

        Assert.False(Factions.State.IsInvited("beta"));
        Assert.False(Factions.Join("beta").Succeeded);
        Assert.DoesNotContain("beta", Factions.UpdateInvitations());
    }

    [Fact]
    public void Enmity_works_in_both_directions()
    {
        world.GiveHackingLevel(10);
        world.BackdoorN00dles();
        world.Player.AddMoney(4000);
        Factions.UpdateInvitations();
        Factions.Join("beta");

        Assert.False(Factions.Join("alpha").Succeeded);
        Assert.True(Factions.IsBlocked(ProgressionTestWorld.FactionCatalog.Factions.Single(f => f.Name == "alpha")));
    }

    [Fact]
    public void Work_needs_membership_and_a_kind_the_faction_offers()
    {
        Assert.False(Factions.StartWork("gamma", FactionWorkKind.Security).Succeeded);   // not joined

        Factions.UpdateInvitations();
        Factions.Join("gamma");

        var wrongKind = Factions.StartWork("gamma", FactionWorkKind.Hacking);
        Assert.False(wrongKind.Succeeded);
        Assert.Contains("security", wrongKind.FailureMessage);

        var started = Factions.StartWork("gamma", FactionWorkKind.Security, ActivityMode.Background);
        Assert.True(started.Succeeded);
        var work = Assert.IsType<FactionWorkActivity>(started.Activity);
        Assert.Equal("gamma", work.Faction.Name);
        Assert.Equal(ActivityMode.Background, work.Mode);
        Assert.Same(work, world.Activities.Current);
    }

    [Fact]
    public void Work_cannot_start_while_busy()
    {
        Factions.UpdateInvitations();
        Factions.Join("gamma");
        world.Activities.StartCrime("sure-thing");

        var result = Factions.StartWork("gamma", FactionWorkKind.Security);

        Assert.False(result.Succeeded);
        Assert.Contains("already busy", result.FailureMessage);
    }

    [Fact]
    public void Starting_work_raises_the_activity_started_event()
    {
        Activity? started = null;
        world.Activities.ActivityStarted += activity => started = activity;
        Factions.UpdateInvitations();
        Factions.Join("gamma");

        Factions.StartWork("gamma", FactionWorkKind.Security);

        Assert.IsType<FactionWorkActivity>(started);
    }

    [Fact]
    public void Work_remembers_the_favor_the_player_had_when_it_began()
    {
        Factions.UpdateInvitations();
        Factions.Join("gamma");
        world.State.Factions.SetFavor("gamma", 30);

        var work = (FactionWorkActivity)Factions.StartWork("gamma", FactionWorkKind.Security).Activity!;

        Assert.Equal(30, work.Favor);
    }

    [Fact]
    public void Faction_work_earns_reputation_with_the_faction_and_experience_over_time()
    {
        world.JoinAlpha();
        world.GiveHackingLevel(100);
        var work = (FactionWorkActivity)Factions.StartWork("alpha", FactionWorkKind.Hacking).Activity!;
        var rates = world.Activities.GetRates(work);
        var experience = world.Player.Skills.GetExperience(SkillKind.Hacking);

        world.ActivitySystem.Update(TimeSpan.FromSeconds(10));

        Assert.Equal(rates.ReputationPerSecond * 10, Factions.GetReputation("alpha"), precision: 9);
        Assert.Equal(rates.ReputationPerSecond * 10, work.ReputationGained, precision: 9);
        Assert.Equal(experience + 10, world.Player.Skills.GetExperience(SkillKind.Hacking), precision: 9);
        Assert.Equal(0, Factions.GetReputation("gamma"));
    }

    [Fact]
    public void Donations_need_favor_and_money()
    {
        world.JoinAlpha();
        world.Player.AddMoney(5_000_000);

        var tooEarly = Factions.Donate("alpha", 2_000_000);
        Assert.False(tooEarly.Succeeded);
        Assert.Contains("favor", tooEarly.Message);

        world.State.Factions.SetFavor("alpha", 150);
        var money = world.Player.Money;

        var donated = Factions.Donate("alpha", 2_000_000);

        Assert.True(donated.Succeeded);
        Assert.Equal(money - 2_000_000, world.Player.Money, precision: 6);
        Assert.Equal(2.0, Factions.GetReputation("alpha"), precision: 9);
    }

    [Fact]
    public void A_donation_must_be_affordable_positive_and_to_a_faction_joined()
    {
        world.JoinAlpha();
        world.State.Factions.SetFavor("alpha", 150);

        Assert.False(Factions.Donate("alpha", 10_000_000).Succeeded);
        Assert.False(Factions.Donate("alpha", 0).Succeeded);
        Assert.False(Factions.Donate("alpha", double.NaN).Succeeded);
        Assert.False(Factions.Donate("gamma", 1).Succeeded);

        Assert.Equal(1000, world.Player.Money);
        Assert.Equal(0, Factions.GetReputation("alpha"));
    }
}

public sealed class FactionSystemTests
{
    [Fact]
    public void It_looks_for_new_invitations_every_few_seconds_of_game_time()
    {
        var world = new ProgressionTestWorld();
        var system = new FactionSystem(world.Factions);

        system.Update(TimeSpan.FromSeconds(1));
        Assert.Empty(world.State.Factions.Invited);

        system.Update(TimeSpan.FromSeconds(1));
        Assert.True(world.State.Factions.IsInvited("gamma"));
    }

    [Fact]
    public void It_ignores_time_that_does_not_pass()
    {
        var world = new ProgressionTestWorld();
        var system = new FactionSystem(world.Factions);

        system.Update(TimeSpan.Zero);
        system.Update(TimeSpan.FromSeconds(-5));
        system.Update(FactionSystem.CheckInterval - TimeSpan.FromMilliseconds(1));

        Assert.Empty(world.State.Factions.Invited);
    }

    [Fact]
    public void It_needs_a_faction_service()
        => Assert.Throws<ArgumentNullException>(() => new FactionSystem(null!));
}
