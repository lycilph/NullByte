using NullByte.Core.Content;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Requirements;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Tests.Infrastructure;

namespace NullByte.Core.Tests;

public sealed class FactionRequirementDescriptionTests
{
    private static Requirements AllKinds() => TestContent.Requirements(
        skills: new Dictionary<string, int>
        {
            [SkillIds.Hacking] = 3,
            [SkillIds.Charisma] = 2
        },
        money: 500m,
        installed: 1,
        companyId: GameContent.OmnitechCompanyId,
        companyReputation: 10d,
        backdooredServers: ["n00dles"]);

    [Fact]
    public void Describe_AllRequirementKinds_ReportsLabelsValuesOrderAndMetState()
    {
        var requirements = AllKinds();
        var state = new RequirementState(
            TestContent.Starter,
            Money: 750m,
            InstalledAugmentations: 1,
            GetSkillLevel: skillId => skillId switch
            {
                SkillIds.Hacking => 4,
                SkillIds.Charisma => 1,
                _ => 0
            },
            GetCompanyReputation: companyId => companyId == GameContent.OmnitechCompanyId ? 5d : 0d,
            HasBackdoor: hostname => hostname == "n00dles");

        var rows = RequirementRules.Describe(state, requirements);

        Assert.Equal(
            [
                new FactionRequirementQueryResult(RequirementKind.Skill, "Charisma", "1", "2", false),
                new FactionRequirementQueryResult(RequirementKind.Skill, "Hacking", "4", "3", true),
                new FactionRequirementQueryResult(RequirementKind.Money, "Money", "$750", "$500", true),
                new FactionRequirementQueryResult(
                    RequirementKind.InstalledAugmentations,
                    "Installed augmentations",
                    "1",
                    "1",
                    true),
                new FactionRequirementQueryResult(RequirementKind.Backdoor, "Backdoor n00dles", "Yes", "Yes", true),
                new FactionRequirementQueryResult(
                    RequirementKind.CompanyReputation,
                    "Omnitech Solutions reputation",
                    "5",
                    "10",
                    false)
            ],
            rows);
        Assert.False(RequirementRules.Meets(state, requirements));
    }

    [Fact]
    public void Meets_Result_AgreesWithRequirementRows()
    {
        var requirements = AllKinds();
        var unmet = new RequirementState(
            TestContent.Starter,
            Money: 0m,
            InstalledAugmentations: 0,
            GetSkillLevel: _ => 0,
            GetCompanyReputation: _ => 0d,
            HasBackdoor: _ => false);
        var met = new RequirementState(
            TestContent.Starter,
            Money: 500m,
            InstalledAugmentations: 1,
            GetSkillLevel: _ => 3,
            GetCompanyReputation: _ => 10d,
            HasBackdoor: _ => true);

        var unmetRows = RequirementRules.Describe(unmet, requirements);
        var metRows = RequirementRules.Describe(met, requirements);

        Assert.Equal(unmetRows.All(row => row.IsMet), RequirementRules.Meets(unmet, requirements));
        Assert.False(unmetRows.All(row => row.IsMet));
        Assert.All(unmetRows, row => Assert.False(row.IsMet));
        Assert.Equal(metRows.All(row => row.IsMet), RequirementRules.Meets(met, requirements));
        Assert.True(metRows.All(row => row.IsMet));
    }

    [Fact]
    public void Describe_NoAdditionalRequirements_ReturnsEmptyRows()
    {
        var requirements = TestContent.Requirements();
        var state = new RequirementState(
            TestContent.Starter,
            0m,
            0,
            _ => 0,
            _ => 0d,
            _ => false);

        var rows = RequirementRules.Describe(state, requirements);

        Assert.Empty(rows);
        Assert.True(RequirementRules.Meets(state, requirements));
    }

    [Fact]
    public void GetFactionsQuery_Ghostline_IncludesRequirementBreakdown()
    {
        var engine = TestGame.CreateEngine();

        var view = engine.ExecuteQuery(new GetFactionsQuery());

        var ghostline = Assert.Single(view.Factions, faction => faction.Id == GameContent.GhostlineFactionId);
        Assert.Collection(
            ghostline.Requirements,
            row =>
            {
                Assert.Equal(RequirementKind.Skill, row.Kind);
                Assert.Equal("Hacking", row.Label);
                Assert.Equal("1", row.Current);
                Assert.Equal("3", row.Required);
                Assert.False(row.IsMet);
            },
            row =>
            {
                Assert.Equal(RequirementKind.Money, row.Kind);
                Assert.Equal("Money", row.Label);
                Assert.Equal("$0", row.Current);
                Assert.Equal("$5,000", row.Required);
                Assert.False(row.IsMet);
            });
    }
}
