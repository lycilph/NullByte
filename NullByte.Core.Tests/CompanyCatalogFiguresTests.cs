using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Player;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Tests.Infrastructure;
using System.Collections.Immutable;

namespace NullByte.Core.Tests;

public sealed class CompanyCatalogFiguresTests
{
    private static ImmutableDictionary<string, double> Rates(params (string SkillId, double Rate)[] rates) =>
        rates.ToImmutableDictionary(pair => pair.SkillId, pair => pair.Rate, StringComparer.Ordinal);

    private static CompanyDefinition TestCompany() => new(
        "test-co",
        "Test Co",
        "A test company.",
        [
            new CompanyCareerDefinition(
                "software",
                "Software",
                [
                    new CompanyRankDefinition(
                        "analyst",
                        "Analyst",
                        50m,
                        4d,
                        Rates((SkillIds.Hacking, 2d), (SkillIds.Charisma, 1d)),
                        Rates((SkillIds.Hacking, 3d), (SkillIds.Charisma, 1d)),
                        0d,
                        10d,
                        ImmutableDictionary<string, int>.Empty)
                ])
        ]);

    [Fact]
    public void GetActivityCatalogQuery_CompanyRanks_ExposeFocusedFiguresAndReputationWeights()
    {
        var setup = TestSetup.Starter with
        {
            Content = new GameContent { Companies = [TestCompany()] },
            Balance = TestBalance.Default with
            {
                JobSalaryMultiplier = 2d,
                JobReputationSkillDivisor = 2d,
                JobReputationMultiplier = 1.5d
            }
        };
        var engine = TestGame.CreateEngine(setup);
        TestGame.ExecuteSuccess(engine, new SetHackingLevelCommand(4), Actor.Ui);
        engine.Commit();

        var rank = Assert.Single(Assert.Single(Assert.Single(
            engine.ExecuteQuery(new GetActivityCatalogQuery()).Companies).Careers).Ranks);

        Assert.Equal(50m, rank.SalaryPerSecond);
        Assert.Equal(4d, rank.ReputationPerSecond);
        Assert.Equal(100d, rank.FocusedSalaryPerSecond, 6);
        Assert.Equal(9.75d, rank.FocusedReputationPerSecond, 6);
        Assert.Equal(2, rank.ReputationWeights.Count);
        Assert.Equal(3d, rank.ReputationWeights[SkillIds.Hacking]);
        Assert.Equal(1d, rank.ReputationWeights[SkillIds.Charisma]);
    }
}
