using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using System.Collections.Immutable;

namespace NullByte.Presentation.Tests.Activities;

public sealed class WorkAdvisorTests
{
    private static ImmutableDictionary<string, double> Map(params (string Key, double Value)[] entries) =>
        entries.ToImmutableDictionary(entry => entry.Key, entry => entry.Value, StringComparer.Ordinal);

    private static CompanyRankQueryResult Rank(
        string id,
        string name,
        double salary = 10d,
        double reputation = 0.2d,
        double requiredReputation = 0d,
        ImmutableDictionary<string, int>? requiredSkills = null,
        bool isCurrent = false,
        ImmutableDictionary<string, double>? weights = null) =>
        new(
            id,
            name,
            "software",
            (decimal)salary,
            reputation,
            Map((SkillIds.Hacking, 0.4d), (SkillIds.Charisma, 0.1d)),
            requiredSkills ?? ImmutableDictionary<string, int>.Empty,
            requiredReputation,
            "Requirements",
            isCurrent,
            salary,
            reputation,
            weights ?? Map((SkillIds.Hacking, 85d), (SkillIds.Charisma, 15d)));

    private static CompanyCareerQueryResult Career(params CompanyRankQueryResult[] ranks) =>
        new("software", "Software", [.. ranks]);

    private static CompanyQueryResult Company(
        CompanyCareerQueryResult career,
        double reputation = 0d,
        bool isEmployed = false,
        string currentCareerId = "",
        string currentRankId = "") =>
        new(
            "pixelworks",
            "Pixelworks",
            "Description",
            reputation,
            isEmployed,
            currentCareerId,
            currentRankId,
            [career]);

    private static SkillView Skill(string id, int level) =>
        new(id, level, 0d, 0d, 100d);

    private static IReadOnlyDictionary<string, SkillView> Skills(params (string Id, int Level)[] skills) =>
        skills.ToDictionary(entry => entry.Id, entry => Skill(entry.Id, entry.Level), StringComparer.Ordinal);

    [Theory]
    [InlineData("Pixelworks", "PI")]
    [InlineData("Ironclad Systems", "IS")]
    [InlineData("Meridian Dynamics", "MD")]
    [InlineData("x", "X")]
    [InlineData("  Pixel  Works  ", "PW")]
    public void Monogram_DerivesTwoUppercaseLettersFromName(string name, string expected)
    {
        Assert.Equal(expected, WorkAdvisor.Monogram(name));
    }

    [Fact]
    public void FindEntryRankIndex_StopsAtFirstUnmetRequirementAndAllowsZeroReputation()
    {
        var career = Career(
            Rank("intern", "Intern"),
            Rank("junior", "Junior", requiredReputation: 100d, requiredSkills: ImmutableDictionary<string, int>.Empty.Add(SkillIds.Hacking, 25)),
            Rank("developer", "Developer", requiredReputation: 500d, requiredSkills: ImmutableDictionary<string, int>.Empty.Add(SkillIds.Hacking, 75)));

        Assert.Equal(0, WorkAdvisor.FindEntryRankIndex(career, 0d, Skills((SkillIds.Hacking, 999))));
        Assert.Equal(1, WorkAdvisor.FindEntryRankIndex(career, 100d, Skills((SkillIds.Hacking, 25))));
        Assert.Equal(1, WorkAdvisor.FindEntryRankIndex(career, 500d, Skills((SkillIds.Hacking, 25))));
        Assert.Equal(2, WorkAdvisor.FindEntryRankIndex(career, 500d, Skills((SkillIds.Hacking, 75))));
    }

    [Fact]
    public void FindEntryRankIndex_NoQualifiedOrMissingSkill_ReturnsMinusOne()
    {
        var blocked = Career(Rank("intern", "Intern", requiredSkills: ImmutableDictionary<string, int>.Empty.Add(SkillIds.Hacking, 25)));
        var zeroSkills = Career(Rank("intern", "Intern", requiredSkills: ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 5)));

        Assert.Equal(-1, WorkAdvisor.FindEntryRankIndex(blocked, 0d, Skills()));
        Assert.Equal(-1, WorkAdvisor.FindEntryRankIndex(blocked, 0d, Skills((SkillIds.Hacking, 24))));
        Assert.Equal(-1, WorkAdvisor.FindEntryRankIndex(zeroSkills, 0d, Skills((SkillIds.Hacking, 99))));
    }

    [Fact]
    public void FindCurrentRankIndex_UsesIsCurrentFlagPerCareer()
    {
        var current = Rank("developer", "Developer", isCurrent: true);
        var career = Career(Rank("intern", "Intern"), current);
        var company = Company(career, isEmployed: true, currentCareerId: "software", currentRankId: "developer");

        Assert.Equal(1, WorkAdvisor.FindCurrentRankIndex(company, career));
        Assert.Equal(-1, WorkAdvisor.FindCurrentRankIndex(Company(Career(Rank("intern", "Intern"))), Career(Rank("intern", "Intern"))));
    }

    [Fact]
    public void NextPromotionRequirements_BuildsReputationAndSkillsInSkillOrderWithProgress()
    {
        var next = Rank(
            "developer",
            "Developer",
            requiredReputation: 500d,
            requiredSkills: ImmutableDictionary<string, int>.Empty
                .Add(SkillIds.Charisma, 10)
                .Add(SkillIds.Hacking, 75));
        var career = Career(Rank("junior", "Junior", isCurrent: true), next);
        var company = Company(career, reputation: 140d, isEmployed: true, currentCareerId: "software", currentRankId: "junior");
        var skills = Skills((SkillIds.Hacking, 38), (SkillIds.Charisma, 10), (SkillIds.Agility, 1));

        var requirements = WorkAdvisor.NextPromotionRequirements(company, career, 0, skills);

        Assert.Equal(3, requirements.Count);
        Assert.Equal("Pixelworks reputation", requirements[0].Label);
        Assert.Equal("140 / 500 · needs 360", requirements[0].ValueText);
        Assert.Equal("needs 360", requirements[0].StatusText);
        Assert.False(requirements[0].IsMet);
        Assert.Equal(0.28d, requirements[0].Progress, 6);
        Assert.Equal("Hacking", requirements[1].Label);
        Assert.Equal("38 / 75 · needs 37", requirements[1].ValueText);
        Assert.Equal(38d / 75d, requirements[1].Progress, 6);
        Assert.Equal("Charisma", requirements[2].Label);
        Assert.Equal("10 / 10 · met", requirements[2].ValueText);
        Assert.Equal("met", requirements[2].StatusText);
        Assert.True(requirements[2].IsMet);
        Assert.Equal(1d, requirements[2].Progress);
        Assert.Contains("needs 37", requirements[1].AutomationName);
    }

    [Fact]
    public void NextPromotionRequirements_TopRankOrMissingSkill_HandlesEdges()
    {
        var top = Career(Rank("lead", "Lead", isCurrent: true));
        var company = Company(top, isEmployed: true, currentCareerId: "software", currentRankId: "lead");
        Assert.Empty(WorkAdvisor.NextPromotionRequirements(company, top, 0, Skills((SkillIds.Hacking, 999))));

        var next = Rank("next", "Next", requiredReputation: 0d, requiredSkills: ImmutableDictionary<string, int>.Empty.Add(SkillIds.Charisma, 5));
        var career = Career(Rank("current", "Current", isCurrent: true), next);
        var requirement = Assert.Single(WorkAdvisor.NextPromotionRequirements(company, career, 0, Skills((SkillIds.Hacking, 99))));
        Assert.Equal("Charisma", requirement.Label);
        Assert.Equal("0 / 5 · needs 5", requirement.ValueText);
        Assert.Equal(0d, requirement.Progress);
    }

    [Fact]
    public void Formatting_OrdersWeightsAndSkillRatesAndFormatsFocusedRates()
    {
        Assert.Equal(
            "Hacking 85% · Charisma 15%",
            WorkAdvisor.FormatWeights(Map((SkillIds.Charisma, 15d), (SkillIds.Hacking, 85d))));
        Assert.Equal(
            "Hacking 80% · Charisma 15% · Strength 5%",
            WorkAdvisor.FormatWeights(Map((SkillIds.Charisma, 15d), (SkillIds.Hacking, 80d), (SkillIds.Strength, 5d))));
        Assert.Equal("—", WorkAdvisor.FormatWeights(Map((SkillIds.Hacking, 0d))));

        Assert.Equal(
            "Hacking +0.4 XP/s · Charisma +0.1 XP/s",
            WorkAdvisor.FormatSkillRates(Map((SkillIds.Charisma, 0.1d), (SkillIds.Hacking, 0.4d), (SkillIds.Strength, 0d))));
        Assert.Equal("—", WorkAdvisor.FormatSkillRates(Map((SkillIds.Hacking, 0d))));

        Assert.Equal("$25/s", WorkAdvisor.FormatSalaryRate(25d));
        Assert.Equal("$4.5/s", WorkAdvisor.FormatSalaryRate(4.5d));
        Assert.Equal("+0.007/s", WorkAdvisor.FormatReputationRate(0.00684d));
        Assert.Equal("+0.06/s", WorkAdvisor.FormatReputationRate(0.06d));
        Assert.Equal("—", WorkAdvisor.FormatReputationRate(0d));
    }
}
