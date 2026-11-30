using System.Text;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

/// <summary>
/// Produces a comparable expected-value baseline for selected non-hacking activities.
/// </summary>
public static class ProgressionSimulationReport
{
    public static string Generate()
    {
        var catalog = ActivityCatalogFactory.CreateDefault();
        var simulator = new ActivityProgressionSimulator(new BalanceConfig(), catalog);
        var duration = TimeSpan.FromHours(8);
        var interval = TimeSpan.FromHours(1);
        var scenarios = new List<ProgressionScenario>
        {
            new("Algorithms course", ProgressionStrategy.Course, "algorithms", duration, interval),
            new("Computer science", ProgressionStrategy.Course, "computer-science", duration, interval)
        };

        scenarios.AddRange(catalog.Crimes.Select(crime =>
            new ProgressionScenario(
                crime.Name,
                ProgressionStrategy.Crime,
                crime.Name,
                duration,
                interval)));

        var output = new StringBuilder();
        output.AppendLine("NullByte activity progression simulation");
        output.AppendLine("========================================");
        output.AppendLine("Expected-value model; skills start at zero XP and money starts at $1,000.");
        output.AppendLine("Crime attempts use probability-weighted rewards rather than random rolls.");
        output.AppendLine("Course scenarios use the first matching facility and focused activity rewards.");
        output.AppendLine();
        output.AppendLine($"{"Scenario",-24} {"Elapsed",10} {"Actions",9} {"Money",14} {"Hack Lvl",10} {"Dex Lvl",9} {"Agi Lvl",9}");

        foreach (var scenario in scenarios)
        {
            var result = simulator.Run(scenario);
            var final = result.FinalSnapshot;
            output.AppendLine(
                $"{scenario.Name,-24} {FormatDuration(result.Elapsed),10} {result.CompletedActions,9:N0} {final.Money,14:N0} {final.Levels[SkillKind.Hacking],10:N0} {final.Levels[SkillKind.Dexterity],9:N0} {final.Levels[SkillKind.Agility],9:N0}");
        }

        output.AppendLine();
        output.AppendLine("This report isolates activity rewards. It does not yet model hacking cycles, job eligibility/promotions, purchases, scripts, or interactions between concurrent systems.");
        return output.ToString();
    }

    private static string FormatDuration(TimeSpan duration)
        => duration.TotalHours >= 1 ? $"{duration.TotalHours:0.#}h" : $"{duration.TotalMinutes:0.#}m";
}
