using System.Reflection;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.Scripting;
using NullByte.Core.Scripting.Progression;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests.Scripting;

public sealed class NullByteProgressionApiTests
{
    private readonly ProgressionTestWorld world = new();
    private readonly NullByteFactionsApi factions;
    private readonly NullByteAugmentationsApi augmentations;

    public NullByteProgressionApiTests()
    {
        factions = new NullByteFactionsApi(world.Factions, world.State.Narrative);
        augmentations = new NullByteAugmentationsApi(world.Augmentations, world.State.Narrative);
    }

    // ---------- factions ----------

    [Fact]
    public void Factions_are_listed_by_name()
        => Assert.Equal(["alpha", "beta", "gamma", "delta"], factions.GetFactions());

    [Fact]
    public void Invitations_and_membership_are_listed()
    {
        Assert.Empty(factions.GetInvitations());
        Assert.Empty(factions.GetJoined());

        world.Factions.UpdateInvitations();
        Assert.Equal(["gamma"], factions.GetInvitations());

        world.Factions.Join("gamma");
        Assert.Empty(factions.GetInvitations());
        Assert.Equal(["gamma"], factions.GetJoined());
    }

    [Fact]
    public void A_faction_is_described_with_the_standing_of_the_player()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 42.5);
        world.State.Factions.SetFavor("alpha", 3);

        var info = factions.GetInfo("ALPHA")!;

        Assert.Equal("alpha", info.Name);
        Assert.Equal("First.", info.Description);
        Assert.True(info.Joined);
        Assert.False(info.Invited);
        Assert.Equal(42.5, info.Reputation);
        Assert.Equal(3, info.Favor);
        Assert.Equal(["hacking", "field"], info.Work);
        Assert.Equal(["beta"], info.Enemies);
    }

    [Fact]
    public void An_invited_faction_says_so()
    {
        world.Factions.UpdateInvitations();

        var info = factions.GetInfo("gamma")!;

        Assert.True(info.Invited);
        Assert.False(info.Joined);
    }

    [Fact]
    public void An_unknown_faction_has_no_info_and_no_reputation()
    {
        Assert.Null(factions.GetInfo("nobody"));
        Assert.Throws<ArgumentException>(() => factions.GetReputation("nobody"));
        Assert.Throws<ArgumentException>(() => factions.GetFavor("nobody"));
        Assert.Throws<ArgumentException>(() => factions.GetInfo(" "));
    }

    [Fact]
    public void Reputation_and_favor_are_read_from_the_game()
    {
        world.State.Factions.AddReputation("gamma", 7);
        world.State.Factions.SetFavor("gamma", 2);

        Assert.Equal(7, factions.GetReputation("Gamma"));
        Assert.Equal(2, factions.GetFavor("Gamma"));
        Assert.Equal(0, factions.GetReputation("alpha"));
    }

    // ---------- augmentations ----------

    [Fact]
    public void Augmentations_are_listed_by_name()
        => Assert.Equal(["boost", "boost-two", "gamma-only", "flux"], augmentations.GetAugmentations());

    [Fact]
    public void Installed_and_queued_augmentations_are_listed()
    {
        world.State.Augmentations.SetInstalled("gamma-only", 1);
        world.State.Augmentations.SetInstalled("boost", 1);
        world.State.Augmentations.RestoreQueued(["flux", "flux"]);

        Assert.Equal(["boost", "gamma-only"], augmentations.GetInstalled());
        Assert.Equal(["flux", "flux"], augmentations.GetQueued());
    }

    [Fact]
    public void What_a_faction_sells_is_listed_whether_or_not_it_is_joined()
    {
        Assert.Equal(["boost", "boost-two", "flux"], augmentations.GetOffered("alpha"));
        Assert.Equal(["gamma-only", "flux"], augmentations.GetOffered("gamma"));
        Assert.Equal(["flux"], augmentations.GetOffered("nobody"));
    }

    [Fact]
    public void An_augmentation_is_described_with_what_it_costs_now()
    {
        var info = augmentations.GetInfo("boost-two")!;

        Assert.Equal("boost-two", info.Name);
        Assert.Equal(["alpha"], info.Factions);
        Assert.Equal(2000, info.Price, precision: 6);
        Assert.Equal(200, info.Reputation, precision: 6);
        Assert.Equal(["boost"], info.Prerequisites);
        Assert.Equal(1.2, info.Effects["hackingSkill"]);
        Assert.Equal(2.0, info.Effects["hackingMoney"]);
        Assert.Equal(0, info.InstalledLevel);
        Assert.Equal(0, info.QueuedCount);
        Assert.False(info.Repeatable);
    }

    [Fact]
    public void The_price_follows_what_has_been_bought()
    {
        world.JoinAlpha();
        world.State.Factions.AddReputation("alpha", 1000);
        world.Player.AddMoney(100_000);

        Assert.Equal(1000, augmentations.GetPrice("boost"), precision: 6);
        world.Augmentations.Purchase("boost");

        Assert.Equal(2000 * 1.9, augmentations.GetPrice("boost-two"), precision: 6);
        Assert.Equal(1, augmentations.GetInfo("boost")!.QueuedCount);
        Assert.Equal(200, augmentations.GetReputationRequirement("boost-two"), precision: 6);
    }

    [Fact]
    public void A_repeatable_augmentation_reports_its_levels()
    {
        world.State.Augmentations.SetInstalled("flux", 2);
        world.State.Augmentations.Queue("flux");

        var info = augmentations.GetInfo("flux")!;

        Assert.True(info.Repeatable);
        Assert.Empty(info.Factions);
        Assert.Equal(2, info.InstalledLevel);
        Assert.Equal(1, info.QueuedCount);
        Assert.Equal(100 * 1.9 * 0 + 100 * Math.Pow(1.14, 3) * 1.9, info.Price, precision: 6);
    }

    [Fact]
    public void An_unknown_augmentation_has_no_info_and_no_price()
    {
        Assert.Null(augmentations.GetInfo("nothing"));
        Assert.Throws<ArgumentException>(() => augmentations.GetPrice("nothing"));
        Assert.Throws<ArgumentException>(() => augmentations.GetReputationRequirement("nothing"));
    }

    [Fact]
    public void The_install_count_is_reported()
    {
        world.State.Augmentations.InstallCount = 4;

        Assert.Equal(4, augmentations.GetInstallCount());
    }

    // ---------- capabilities ----------

    [Fact]
    public void In_the_tutorial_the_apis_need_the_capabilities()
    {
        world.State.Narrative.Mode = NarrativeProgressionMode.Tutorial;

        Assert.Throws<InvalidOperationException>(() => factions.GetFactions());
        Assert.Throws<InvalidOperationException>(() => factions.GetInfo("alpha"));
        Assert.Throws<InvalidOperationException>(() => augmentations.GetAugmentations());
        Assert.Throws<InvalidOperationException>(() => augmentations.GetPrice("boost"));

        world.State.Narrative.UnlockCapability("factions.inspect");
        Assert.NotEmpty(factions.GetFactions());
        Assert.Throws<InvalidOperationException>(() => augmentations.GetAugmentations());

        world.State.Narrative.UnlockCapability("augmentations.inspect");
        Assert.NotEmpty(augmentations.GetAugmentations());
    }

    [Fact]
    public void Services_are_required()
    {
        Assert.Throws<ArgumentNullException>(() => new NullByteFactionsApi(null!));
        Assert.Throws<ArgumentNullException>(() => new NullByteAugmentationsApi(null!));
    }

    // ---------- the nb object ----------

    [Fact]
    public void Every_method_of_the_new_apis_has_a_ram_cost()
    {
        foreach (var api in new[] { typeof(INullByteFactionsApi), typeof(INullByteAugmentationsApi) })
        {
            foreach (var method in api.GetMethods())
                Assert.NotNull(method.GetCustomAttribute<RamCostAttribute>());
        }
    }

    [Fact]
    public void The_nb_object_exposes_both_apis_from_the_services_it_is_given()
    {
        var api = CreateApi(world, withServices: true);

        Assert.Equal(["alpha", "beta", "gamma", "delta"], api.Factions.GetFactions());
        Assert.Equal(["boost", "boost-two", "gamma-only", "flux"], api.Augmentations.GetAugmentations());
    }

    [Fact]
    public void The_nb_object_reports_nothing_when_it_is_given_no_factions()
    {
        var api = CreateApi(world, withServices: false);

        Assert.Empty(api.Factions.GetFactions());
        Assert.Empty(api.Factions.GetJoined());
        Assert.Empty(api.Augmentations.GetAugmentations());
        Assert.Equal(0, api.Augmentations.GetInstallCount());
    }

    [Fact]
    public void The_api_interface_has_both_sub_apis()
    {
        Assert.Equal(typeof(INullByteFactionsApi), typeof(INullByteApi).GetProperty("Factions")!.PropertyType);
        Assert.Equal(typeof(INullByteAugmentationsApi), typeof(INullByteApi).GetProperty("Augmentations")!.PropertyType);
    }

    private static INullByteApi CreateApi(ProgressionTestWorld world, bool withServices)
    {
        var scheduler = new NullByte.Core.Time.GameScheduler(new NullByte.Core.Time.FakeGameClock());
        var networkService = new NullByte.Core.Services.NetworkService(world.State, scheduler, world.Formulas.Network);
        var botnet = new NullByte.Core.Services.BotnetService(world.State, world.Formulas.Botnet);
        var cloud = new NullByte.Core.Services.CloudServerService(world.State, new NullByte.Core.Formulas.CloudServerFormulas(world.Balance));
        var actions = new NullByte.Core.Services.ServerActions(world.State, scheduler, world.Formulas.ServerOperations, world.Formulas.Skills, new ScriptedRandom());

        var factory = withServices
            ? new NullByteApiFactory(world.State, scheduler, networkService, botnet, cloud, actions, world.Activities, world.Formulas,
                new RecordingOutput(), world.Factions, world.Augmentations)
            : new NullByteApiFactory(world.State, scheduler, networkService, botnet, cloud, actions, world.Activities, world.Formulas,
                new RecordingOutput());

        return factory.Create(new NoScriptOperations(), world.State.Player.HomeServerId, 1, CancellationToken.None);
    }

    private sealed class NoScriptOperations : IScriptOperations
    {
        public IReadOnlyList<ScriptProcessInfo> ProcessesRunning(string hostname) => [];
        public Task<int> StartSimple(string hostname, string filename, IReadOnlyList<string> args, int threads = 1) => Task.FromResult(1);
        public bool Kill(int pid) => false;
        public int KillAll() => 0;
        public bool ScriptRunning(string filename, string hostname) => false;
        public double GetScriptRam(string filename, string hostname) => 0;
    }
}
