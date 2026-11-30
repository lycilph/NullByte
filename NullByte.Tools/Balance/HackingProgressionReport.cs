using System.Text;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

/// <summary>Compares hack-only and hack/grow/weaken strategies on the initial network.</summary>
public static class HackingProgressionReport
{
    public static string Generate()
    {
        var network = InitialGameStateFactory.Create().Network;
        var targets = network.Servers
            .Where(server => server.MaximumMoney > 0 && server.RequiredHackingLevel <= 1)
            .OrderBy(server => server.RequiredHackingLevel)
            .ThenBy(server => server.Hostname, StringComparer.Ordinal)
            .ToArray();
        var simulator = new HackingProgressionSimulator(new BalanceConfig());
        var output = new StringBuilder();

        output.AppendLine("NullByte hacking progression simulation");
        output.AppendLine("=======================================");
        output.AppendLine("Single-thread, single-target expected-value model; starts at hacking level 1 and $1,000.");
        output.AppendLine("Hack-only stops when the target is depleted. Hack/grow/weaken repeats one of each operation sequentially.");
        output.AppendLine("Root access is assumed once the target's hacking-level requirement is met; no port requirements are modeled.");
        output.AppendLine();

        foreach (var target in targets)
        {
            var definition = new HackingTarget(
                target.Hostname,
                target.MaximumMoney,
                target.Money,
                target.BaseDifficulty,
                target.MinimumSecurity,
                target.Security,
                target.RequiredHackingLevel,
                target.GrowthParameter);

            foreach (var strategy in Enum.GetValues<HackingProgressionStrategy>())
            {
                var scenario = new HackingProgressionScenario(
                    $"{target.Hostname} {strategy}",
                    strategy,
                    definition,
                    TimeSpan.FromHours(8),
                    TimeSpan.FromHours(1));

                var result = simulator.Run(scenario);
                var final = result.FinalSnapshot;
                output.AppendLine(
                    $"{target.Hostname,-18} {strategy,-18} {result.Elapsed.TotalHours,7:0.##}h {final.PlayerMoney,14:N0} {final.HackingLevel,9:N0} {final.TargetMoney,14:N0} {final.TargetSecurity,10:0.000}");
            }
        }

        output.AppendLine();
        output.AppendLine("Results are theoretical expected values, not a script scheduler or a multi-host workload simulation.");
        return output.ToString();
    }
}
