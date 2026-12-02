using NullByte.Core.Domain;
using NullByte.Core.Domain.Progression;
using NullByte.Core.World;

namespace NullByte.Core.Tests.Progression;

public sealed class ProgressionCatalogLoaderTests
{
    private readonly ProgressionCatalogLoader loader = new();

    private const string Factions = """
        { "factions": [
          { "name": "alpha", "description": "First.", "work": ["hacking"],
            "requirements": { "hackingLevel": 5, "backdooredServers": ["n00dles"], "money": 100, "skillLevels": { "Strength": 3 }, "installedAugmentations": 1, "companyReputation": { "pixelworks": 50 } },
            "enemies": ["beta"] },
          { "name": "beta", "description": "Second.", "work": ["field", "security"], "enemies": ["alpha"] }
        ] }
        """;

    private static string Augmentations(string entry) => $$"""{ "augmentations": [ {{entry}} ] }""";

    [Fact]
    public void Factions_load_with_all_their_requirements()
    {
        var catalog = loader.LoadFactions(Factions);

        var alpha = catalog.Factions[0];
        Assert.Equal("alpha", alpha.Name);
        Assert.Equal(5, alpha.Requirements.HackingLevel);
        Assert.Equal(["n00dles"], alpha.Requirements.BackdooredServers);
        Assert.Equal(100, alpha.Requirements.Money);
        Assert.Equal(3, alpha.Requirements.SkillLevels[SkillKind.Strength]);
        Assert.Equal(1, alpha.Requirements.InstalledAugmentations);
        Assert.Equal(50, alpha.Requirements.CompanyReputation["pixelworks"]);
        Assert.Equal(["beta"], alpha.Enemies);
        Assert.Equal([FactionWorkKind.Hacking], alpha.WorkKinds);

        var beta = catalog.Factions[1];
        Assert.Equal([FactionWorkKind.Field, FactionWorkKind.Security], beta.WorkKinds);
        Assert.Equal(FactionRequirements.None, beta.Requirements);
        Assert.True(catalog.TryGet("ALPHA", out _));
    }

    [Theory]
    [InlineData("""{ "factions": [ { "name": "Bad Name", "description": "x", "work": ["hacking"] } ] }""", "name")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "", "work": ["hacking"] } ] }""", "description")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": [] } ] }""", "at least one kind of work")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["napping"] } ] }""", "unknown work")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking", "hacking"] } ] }""", "twice")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"], "enemies": ["ghost"] } ] }""", "unknown enemy")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"], "enemies": ["a"] } ] }""", "own enemy")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"], "requirements": { "hackingLevel": -1 } } ] }""", "hackingLevel")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"], "requirements": { "skillLevels": { "luck": 3 } } } ] }""", "unknown skill")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"], "requirements": { "companyReputation": { "acme": 0 } } } ] }""", "more than zero")]
    [InlineData("""{ "factions": [ { "name": "a", "description": "x", "work": ["hacking"] }, { "name": "a", "description": "y", "work": ["hacking"] } ] }""", "defined twice")]
    public void Invalid_factions_are_rejected_with_a_message_that_names_the_problem(string json, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => loader.LoadFactions(json));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void Broken_json_is_reported_as_invalid_data()
    {
        Assert.Throws<InvalidDataException>(() => loader.LoadFactions("{ nope"));
        Assert.Throws<ArgumentException>(() => loader.LoadFactions(" "));
    }

    [Fact]
    public void Augmentations_load_with_effects_and_prerequisites()
    {
        var catalog = loader.LoadAugmentations("""
            { "augmentations": [
              { "name": "one", "description": "x", "factions": ["alpha"], "basePrice": 10, "baseReputation": 5, "effects": { "hackingSkill": 1.1, "BotnetCost": 0.9 } },
              { "name": "two", "description": "x", "factions": ["alpha", "beta"], "basePrice": 20, "baseReputation": 6, "prerequisites": ["one"], "effects": { "jobSalary": 1.2 } },
              { "name": "flux", "description": "x", "basePrice": 5, "baseReputation": 1, "repeatable": true, "effects": { "hackingSkill": 1.01 } }
            ] }
            """, loader.LoadFactions(Factions));

        Assert.Equal(3, catalog.Augmentations.Count);
        Assert.Equal(1.1, catalog.Augmentations[0].Effects[ModifierKind.HackingSkill]);
        Assert.Equal(0.9, catalog.Augmentations[0].Effects[ModifierKind.BotnetCost]);
        Assert.Equal(["one"], catalog.Augmentations[1].Prerequisites);
        Assert.True(catalog.Augmentations[2].Repeatable);
        Assert.Equal(["one", "two", "flux"], catalog.GetOfferedBy("alpha").Select(a => a.Name).ToArray());
        Assert.Equal(["two", "flux"], catalog.GetOfferedBy("beta").Select(a => a.Name).ToArray());
    }

    [Theory]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["nobody"], "basePrice": 1, "baseReputation": 1, "effects": { "hackingSkill": 1.1 } }""", "unknown faction")]
    [InlineData("""{ "name": "x", "description": "d", "basePrice": 1, "baseReputation": 1, "effects": { "hackingSkill": 1.1 } }""", "at least one faction")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "repeatable": true, "basePrice": 1, "baseReputation": 1, "effects": { "hackingSkill": 1.1 } }""", "must not list any")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 0, "baseReputation": 1, "effects": { "hackingSkill": 1.1 } }""", "basePrice")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": -1, "effects": { "hackingSkill": 1.1 } }""", "baseReputation")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "effects": { } }""", "at least one thing")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "effects": { "luck": 1.1 } }""", "unknown effect")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "effects": { "hackingSkill": 0 } }""", "more than zero")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "prerequisites": ["missing"], "effects": { "hackingSkill": 1.1 } }""", "unknown prerequisite")]
    [InlineData("""{ "name": "x", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "prerequisites": ["x"], "effects": { "hackingSkill": 1.1 } }""", "need itself")]
    public void Invalid_augmentations_are_rejected_with_a_message_that_names_the_problem(string entry, string expected)
    {
        var exception = Assert.Throws<InvalidDataException>(() => loader.LoadAugmentations(Augmentations(entry), loader.LoadFactions(Factions)));

        Assert.Contains(expected, exception.Message);
    }

    [Fact]
    public void Prerequisites_that_lead_back_to_themselves_are_rejected()
    {
        const string json = """
            { "augmentations": [
              { "name": "a", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "prerequisites": ["b"], "effects": { "hackingSkill": 1.1 } },
              { "name": "b", "description": "d", "factions": ["alpha"], "basePrice": 1, "baseReputation": 1, "prerequisites": ["a"], "effects": { "hackingSkill": 1.1 } }
            ] }
            """;

        var exception = Assert.Throws<InvalidDataException>(() => loader.LoadAugmentations(json, loader.LoadFactions(Factions)));

        Assert.Contains("needs itself", exception.Message);
    }
}

/// <summary>The data that ships with the game has to be consistent with the rest of it.</summary>
public sealed class ShippedProgressionDataTests
{
    private static readonly FactionCatalog Factions = ProgressionCatalogFactory.CreateDefaultFactions();
    private static readonly AugmentationCatalog Augmentations = ProgressionCatalogFactory.CreateDefaultAugmentations(Factions);

    [Fact]
    public void The_shipped_data_loads()
    {
        Assert.NotEmpty(Factions.Factions);
        Assert.NotEmpty(Augmentations.Augmentations);
    }

    [Fact]
    public void Every_backdoor_a_faction_asks_for_is_on_a_server_in_the_game()
    {
        var network = InitialGameStateFactory.Create().Network;

        foreach (var hostname in Factions.Factions.SelectMany(f => f.Requirements.BackdooredServers))
            Assert.True(network.TryGetServer(hostname, out _), $"'{hostname}' is not in the initial network.");
    }

    [Fact]
    public void Every_company_a_faction_asks_for_is_in_the_activity_catalog()
    {
        var activities = ActivityCatalogFactory.CreateDefault();

        foreach (var company in Factions.Factions.SelectMany(f => f.Requirements.CompanyReputation.Keys))
            Assert.True(activities.TryGetCompany(company, out _), $"'{company}' is not a company.");
    }

    [Fact]
    public void Enmity_goes_both_ways()
    {
        foreach (var faction in Factions.Factions)
        {
            foreach (var enemy in faction.Enemies)
            {
                Assert.True(Factions.TryGet(enemy, out var other));
                Assert.Contains(faction.Name, other.Enemies);
            }
        }
    }

    [Fact]
    public void Every_faction_sells_something_and_no_augmentation_is_left_without_a_seller()
    {
        foreach (var faction in Factions.Factions)
            Assert.Contains(Augmentations.Augmentations, a => a.Factions.Contains(faction.Name));
    }

    [Fact]
    public void There_is_a_repeatable_augmentation()
        => Assert.Contains(Augmentations.Augmentations, a => a.Repeatable);

    [Fact]
    public void The_first_augmentations_are_within_reach_of_an_early_player()
    {
        // The cheapest augmentation of the faction that asks for the least has to be affordable early on.
        var ghostline = Factions.Factions.Single(f => f.Name == "ghostline");

        Assert.Equal(50, ghostline.Requirements.HackingLevel);
        Assert.True(Augmentations.GetOfferedBy("ghostline").Where(a => !a.Repeatable).Min(a => a.BasePrice) <= 100_000);
    }

    [Fact]
    public void A_prerequisite_is_never_sold_only_by_enemies_of_the_faction_that_sells_the_augmentation()
    {
        // A prerequisite that can only be bought in a faction the player cannot join together with the seller would be a trap.
        foreach (var augmentation in Augmentations.Augmentations)
        {
            foreach (var prerequisite in augmentation.Prerequisites)
            {
                Assert.True(Augmentations.TryGet(prerequisite, out var required));

                var compatible = required.Factions.Any(seller => augmentation.Factions.Any(buyer =>
                    seller == buyer
                    || (Factions.TryGet(seller, out var sellerFaction) && !sellerFaction.Enemies.Contains(buyer))));

                Assert.True(compatible, $"'{augmentation.Name}' needs '{prerequisite}', which only enemy factions sell.");
            }
        }
    }
}
