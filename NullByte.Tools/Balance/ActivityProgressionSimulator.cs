using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

/// <summary>
/// Runs deterministic expected-value simulations for courses and crimes.
/// This is an analytical model, not a replacement for the live game systems.
/// </summary>
public sealed class ActivityProgressionSimulator
{
    private readonly ActivityCatalog catalog;
    private readonly ActivityFormulas activityFormulas;
    private readonly SkillFormulas skillFormulas;

    public ActivityProgressionSimulator(BalanceConfig balance, ActivityCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(balance);
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        activityFormulas = new ActivityFormulas(balance);
        skillFormulas = new SkillFormulas(balance);
    }

    public ProgressionSimulationResult Run(ProgressionScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ValidateScenario(scenario);

        var skills = new PlayerSkills();
        var money = scenario.InitialMoney;
        var elapsed = TimeSpan.Zero;
        var crimeElapsed = TimeSpan.Zero;
        var completedActions = 0;
        var snapshots = new List<ProgressionSnapshot>();
        var nextSnapshot = TimeSpan.Zero;
        var stopReason = ProgressionStopReason.DurationReached;

        var course = scenario.Strategy == ProgressionStrategy.Course
            ? ResolveCourse(scenario)
            : null;
        var facility = course is null ? null : ResolveFacility(scenario, course);
        var crime = scenario.Strategy == ProgressionStrategy.Crime
            ? ResolveCrime(scenario)
            : null;

        var rates = course is null
            ? null
            : activityFormulas.CalculateClassRates(course, facility!, scenario.Mode);

        AddSnapshot();

        while (elapsed < scenario.Duration)
        {
            var step = TimeSpan.FromSeconds(Math.Min(1, (scenario.Duration - elapsed).TotalSeconds));
            var seconds = step.TotalSeconds;

            if (rates is not null)
            {
                var moneyDelta = rates.MoneyPerSecond * seconds;
                if (moneyDelta < 0 && money < -moneyDelta)
                {
                    stopReason = ProgressionStopReason.CannotAfford;
                    break;
                }

                money += moneyDelta;
                AddExperience(rates.ExperiencePerSecond, seconds);
            }
            else
            {
                var attemptDuration = TimeSpan.FromSeconds(crime!.DurationSeconds);
                crimeElapsed += step;
                while (crimeElapsed >= attemptDuration)
                {
                    crimeElapsed -= attemptDuration;
                    ApplyExpectedCrimeAttempt(crime);
                    completedActions++;
                }
            }

            elapsed += step;

            if (elapsed >= nextSnapshot + scenario.SampleInterval)
            {
                nextSnapshot = elapsed;
                AddSnapshot();
            }
        }

        if (snapshots[^1].Elapsed != elapsed)
            AddSnapshot();

        return new ProgressionSimulationResult(scenario, snapshots, elapsed, completedActions, stopReason);

        void AddSnapshot()
        {
            var experience = Enum.GetValues<SkillKind>()
                .ToDictionary(kind => kind, skills.GetExperience);
            var levels = experience.ToDictionary(
                entry => entry.Key,
                entry => skillFormulas.CalculateLevel(entry.Key, entry.Value));
            snapshots.Add(new ProgressionSnapshot(elapsed, money, experience, levels, completedActions));
        }

        void AddExperience(IReadOnlyDictionary<SkillKind, double> perSecond, double duration)
        {
            foreach (var (skill, amount) in perSecond)
                skills.AddExperience(skill, amount * duration);
        }

        void ApplyExpectedCrimeAttempt(Crime definition)
        {
            var chance = activityFormulas.CalculateCrimeSuccessChance(definition, skills);
            var success = activityFormulas.CalculateCrimeRewards(definition, scenario.Mode, succeeded: true);
            var failure = activityFormulas.CalculateCrimeRewards(definition, scenario.Mode, succeeded: false);

            money += chance * success.Money;
            foreach (var skill in Enum.GetValues<SkillKind>())
            {
                var expectedExperience =
                    chance * success.Experience.GetValueOrDefault(skill)
                    + (1.0 - chance) * failure.Experience.GetValueOrDefault(skill);
                skills.AddExperience(skill, expectedExperience);
            }
        }
    }

    private Course ResolveCourse(ProgressionScenario scenario)
        => catalog.Courses.FirstOrDefault(course =>
               course.Name.Equals(scenario.ActivityName, StringComparison.OrdinalIgnoreCase))
           ?? throw new ArgumentException($"Unknown course '{scenario.ActivityName}'.", nameof(scenario));

    private TrainingFacility ResolveFacility(ProgressionScenario scenario, Course course)
    {
        var facility = scenario.FacilityName is null
            ? catalog.Facilities.FirstOrDefault(candidate => candidate.Kind == course.Kind)
            : catalog.Facilities.FirstOrDefault(candidate =>
                candidate.Name.Equals(scenario.FacilityName, StringComparison.OrdinalIgnoreCase));

        if (facility is null || facility.Kind != course.Kind)
            throw new ArgumentException(
                $"No matching facility was found for course '{course.Name}'.",
                nameof(scenario));

        return facility;
    }

    private Crime ResolveCrime(ProgressionScenario scenario)
        => catalog.Crimes.FirstOrDefault(crime =>
               crime.Name.Equals(scenario.ActivityName, StringComparison.OrdinalIgnoreCase))
           ?? throw new ArgumentException($"Unknown crime '{scenario.ActivityName}'.", nameof(scenario));

    private static void ValidateScenario(ProgressionScenario scenario)
    {
        if (string.IsNullOrWhiteSpace(scenario.Name))
            throw new ArgumentException("Scenario name cannot be empty.", nameof(scenario));
        if (string.IsNullOrWhiteSpace(scenario.ActivityName))
            throw new ArgumentException("Activity name cannot be empty.", nameof(scenario));
        if (!double.IsFinite(scenario.InitialMoney) || scenario.InitialMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Initial money must be finite and non-negative.");
        if (scenario.Duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Duration must be positive.");
        if (scenario.SampleInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Sample interval must be positive.");
        if (scenario.Strategy is not ProgressionStrategy.Course and not ProgressionStrategy.Crime)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Unsupported progression strategy.");
    }
}
