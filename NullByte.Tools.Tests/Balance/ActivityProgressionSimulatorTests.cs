using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Tools.Balance;

namespace NullByte.Tools.Tests.Balance;

public sealed class ActivityProgressionSimulatorTests
{
    [Fact]
    public void Run_CourseAccumulatesExperienceAndSpendsMoney()
    {
        var simulator = CreateSimulator();
        var scenario = new ProgressionScenario(
            "paid course",
            ProgressionStrategy.Course,
            "algorithms",
            TimeSpan.FromSeconds(3),
            TimeSpan.FromSeconds(1),
            InitialMoney: 5);

        var result = simulator.Run(scenario);

        Assert.Equal(2, result.Elapsed.TotalSeconds);
        Assert.Equal(2, result.FinalSnapshot.Experience[SkillKind.Hacking]);
        Assert.Equal(1, result.FinalSnapshot.Money);
        Assert.Equal(ProgressionStopReason.CannotAfford, result.StopReason);
    }

    [Fact]
    public void Run_CrimeUsesExpectedRewardsAndIsRepeatable()
    {
        var simulator = CreateSimulator();
        var scenario = new ProgressionScenario(
            "expected crime",
            ProgressionStrategy.Crime,
            "shoplift",
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(1),
            InitialMoney: 10);

        var first = simulator.Run(scenario);
        var second = simulator.Run(scenario);

        Assert.Equal(first.FinalSnapshot.Money, second.FinalSnapshot.Money, precision: 10);
        Assert.Equal(
            first.FinalSnapshot.Experience[SkillKind.Dexterity],
            second.FinalSnapshot.Experience[SkillKind.Dexterity],
            precision: 10);
        Assert.Equal(2, first.CompletedActions);
        Assert.Equal(ProgressionStopReason.DurationReached, first.StopReason);
    }

    [Fact]
    public void Run_CrimeInterpolatesSuccessAndFailureExperience()
    {
        var simulator = CreateSimulator();
        var scenario = new ProgressionScenario(
            "expected crime",
            ProgressionStrategy.Crime,
            "shoplift",
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1),
            InitialMoney: 0);

        var result = simulator.Run(scenario);
        var successChance = 2.0 / (0.02 * 975.0);

        Assert.Equal(100.0 * successChance, result.FinalSnapshot.Money, precision: 10);
        Assert.Equal(10.0 * (0.25 + 0.75 * successChance), result.FinalSnapshot.Experience[SkillKind.Dexterity], precision: 10);
    }

    [Fact]
    public void Run_RejectsUnknownActivity()
    {
        var simulator = CreateSimulator();
        var scenario = new ProgressionScenario(
            "unknown",
            ProgressionStrategy.Course,
            "missing",
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1));

        Assert.Throws<ArgumentException>(() => simulator.Run(scenario));
    }

    private static ActivityProgressionSimulator CreateSimulator()
    {
        var catalog = new ActivityCatalog(
            [new TrainingFacility("university", FacilityKind.University, 1, 1)],
            [
                new Course(
                    "algorithms",
                    FacilityKind.University,
                    2,
                    new Dictionary<SkillKind, double> { [SkillKind.Hacking] = 1 })
            ],
            [],
            [
                new Crime(
                    "shoplift",
                    1,
                    100,
                    0.02,
                    new Dictionary<SkillKind, double> { [SkillKind.Dexterity] = 10 },
                    new Dictionary<SkillKind, double>
                    {
                        [SkillKind.Dexterity] = 1,
                        [SkillKind.Agility] = 1
                    })
            ]);
        return new ActivityProgressionSimulator(new BalanceConfig(), catalog);
    }
}
