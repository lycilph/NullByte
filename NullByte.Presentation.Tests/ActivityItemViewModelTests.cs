using System.Collections.ObjectModel;
using System.Globalization;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Presentation.ViewModels.Workspace.Activities;
using NullByte.ViewModels.Workspace;

namespace NullByte.Presentation.Tests;

public sealed class ActivityItemViewModelTests
{
    [Theory]
    [InlineData(0.92, "Low")]
    [InlineData(0.25, "Medium")]
    [InlineData(0.02, "High")]
    public void CrimeItem_Update_ClassifiesRiskFromSuccessChance(double chance, string expectedRisk)
    {
        var item = new CrimeItemViewModel(Crime(chance, duration: 4, money: 720));

        Assert.Equal(expectedRisk, item.Risk);
    }

    [Fact]
    public void CrimeItem_Update_ComputesExpectedIncomePerSecond()
    {
        var item = new CrimeItemViewModel(Crime(0.25, duration: 4, money: 720));

        Assert.Equal(45, item.ExpectedMoneyPerSecond, precision: 6);

        item.Update(Crime(0.5, duration: 4, money: 720));

        Assert.Equal(90, item.ExpectedMoneyPerSecond, precision: 6);
    }

    [Fact]
    public void CourseItem_ApplyFacility_SwitchesBetweenFacilityOffers()
    {
        var item = new CourseItemViewModel(Course());

        item.ApplyFacility("rothman");
        var rothmanExperience = item.ExperiencePerSecond;
        item.ApplyFacility("summit");

        Assert.Equal(2, rothmanExperience);
        Assert.Equal(4, item.ExperiencePerSecond);
        Assert.Equal("Hacking", item.PrimarySkill);
    }

    [Fact]
    public void CourseItem_ApplyFacility_FreeCourseShowsNoCost()
    {
        var free = new CourseView(
            "computer-science",
            "Computer Science",
            [],
            [new CourseOfferView("rothman", 0m, [new SkillValueView("Hacking", 0.5)])]);
        var item = new CourseItemViewModel(free);

        item.ApplyFacility("rothman");

        Assert.Equal("Free", item.CostText);
        Assert.Equal("No cost", item.EfficiencyText);
    }

    [Fact]
    public void CourseItem_ApplyFacility_UnknownFacilityClearsOfferText()
    {
        var item = new CourseItemViewModel(Course());
        item.ApplyFacility("rothman");

        item.ApplyFacility(null);

        Assert.Equal("", item.CostText);
        Assert.Equal(0, item.ExperiencePerSecond);
    }

    [Fact]
    public void CourseItem_UpdateProgress_ReportsLevelProgressAndTimeToNextLevel()
    {
        var item = new CourseItemViewModel(Course());
        item.ApplyFacility("summit");

        item.UpdateProgress(level: 7, experience: 150, experienceAtLevel: 100, experienceForNextLevel: 200);

        Assert.Equal(7, item.Level);
        Assert.Equal(0.5, item.LevelProgress, precision: 6);
        Assert.Equal("13s", item.EtaText);
    }

    [Fact]
    public void WorkCareerItem_Update_ShowsReputationProgressOnlyWhenEmployedWithANextRank()
    {
        var item = new WorkCareerItemViewModel("acme", "Acme", Career(isEmployed: true, nextRankReputation: 500));

        item.Update(Career(isEmployed: true, nextRankReputation: 500), reputation: 250.25);
        var employedProgress = (item.ShowReputationProgress, item.ReputationProgress);
        var tooltip = item.ReputationTooltip;
        item.Update(Career(isEmployed: false, nextRankReputation: 500), reputation: 250);
        var notEmployed = item.ShowReputationProgress;
        item.Update(Career(isEmployed: true, nextRankReputation: null), reputation: 250);
        var topRank = item.ShowReputationProgress;

        Assert.True(employedProgress.ShowReputationProgress);
        Assert.Equal(0.5005, employedProgress.ReputationProgress, precision: 6);
        Assert.Equal(
            string.Format(
                CultureInfo.CurrentCulture,
                "Acme reputation: {0:N2}\nNext promotion: {1:N2}\nRemaining: {2:N2}",
                250.25,
                500,
                249.75),
            tooltip);
        Assert.False(notEmployed);
        Assert.False(topRank);
    }

    [Fact]
    public void WorkCareerItem_UpdateReputation_RecomputesProgressWithoutANewConfiguration()
    {
        var item = new WorkCareerItemViewModel("acme", "Acme", Career(isEmployed: true, nextRankReputation: 500));
        item.Update(Career(isEmployed: true, nextRankReputation: 500), reputation: 100);

        item.UpdateReputation(400);

        Assert.True(item.ShowReputationProgress);
        Assert.Equal(0.8, item.ReputationProgress, precision: 6);
    }

    [Fact]
    public void WorkCompanyItem_UpdateReputation_UpdatesEveryCareer()
    {
        var company = new WorkCompanyView("acme", "Acme", 0, [Career(isEmployed: true, nextRankReputation: 200)]);
        var item = new WorkCompanyItemViewModel(company);

        item.UpdateReputation(50);

        Assert.Equal(0.25, Assert.Single(item.Careers).ReputationProgress, precision: 6);
    }

    [Fact]
    public void WorkCareerItem_Update_LabelsEntryAndCurrentRanks()
    {
        var item = new WorkCareerItemViewModel("acme", "Acme", Career(isEmployed: false, nextRankReputation: 100));

        Assert.Equal("Entry rank", item.RankLabel);
        Assert.Equal("Apply as Junior Developer", item.ActionText);

        item.Update(Career(isEmployed: true, nextRankReputation: 100), reputation: 0);

        Assert.Equal("Current rank", item.RankLabel);
        Assert.Equal("Work as Junior Developer", item.ActionText);
    }

    [Fact]
    public void WorkCompanyItem_Update_SummarisesEmployedRankOrNotEmployed()
    {
        var notEmployed = new WorkCompanyView("acme", "Acme", 0, [Career(isEmployed: false, nextRankReputation: 100)]);
        var employed = new WorkCompanyView("acme", "Acme", 40, [Career(isEmployed: true, nextRankReputation: 100)]);
        var item = new WorkCompanyItemViewModel(notEmployed);
        var initial = item.Summary;

        item.Update(employed);

        Assert.Equal("Not employed", initial);
        Assert.Equal("Junior Developer", item.Summary);
        Assert.Single(item.Careers);
    }

    [Fact]
    public void CollectionSync_Update_KeepsExistingItemsAndFollowsSourceOrder()
    {
        var items = new ObservableCollection<Entry>();
        string[] first = ["a", "b", "c"];
        CollectionSync.Update(items, first, key => key, item => item.Key, key => new Entry(key), (item, key) => item.Seen++);
        var a = items[0];
        var c = items[2];

        string[] second = ["c", "a", "d"];
        CollectionSync.Update(items, second, key => key, item => item.Key, key => new Entry(key), (item, key) => item.Seen++);

        Assert.Equal(["c", "a", "d"], items.Select(item => item.Key));
        Assert.Same(c, items[0]);
        Assert.Same(a, items[1]);
        Assert.Equal(1, a.Seen);
    }

    [Theory]
    [InlineData(0.2, "1s")]
    [InlineData(45, "45s")]
    [InlineData(130, "2m 10s")]
    [InlineData(3900, "1h 5m")]
    public void ActivityText_Duration_FormatsSecondsMinutesAndHours(double seconds, string expected)
    {
        Assert.Equal(expected, ActivityText.Duration(seconds));
    }

    private static CrimeOptionView Crime(double chance, double duration, double money) =>
        new("mug", "Mug", duration, money, chance, [new SkillValueView("Strength", 3)]);

    private static CourseView Course() => new(
        "algorithms",
        "Algorithms",
        [],
        [
            new CourseOfferView("rothman", 40m, [new SkillValueView("Hacking", 2)]),
            new CourseOfferView("summit", 120m, [new SkillValueView("Hacking", 4)])
        ]);

    private static WorkCareerView Career(bool isEmployed, double? nextRankReputation) => new(
        "software",
        "Software",
        isEmployed,
        "Junior Developer",
        0,
        10,
        0.2,
        [new SkillValueView("Hacking", 0.4)],
        nextRankReputation);

    private sealed class Entry(string key)
    {
        public string Key { get; } = key;
        public int Seen { get; set; }
    }
}
