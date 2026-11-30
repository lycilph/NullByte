using System.Text;
using System.Text.Json;
using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Domain.Activities;
using NullByte.Core.Formulas;
using NullByte.Core.World;

namespace NullByte.Tools.Balance;

public static class BalanceReport
{
    private static readonly int[] SkillMilestones = [1, 5, 10, 25, 50, 100, 150, 200, 300, 500, 1_000];
    private static readonly int[] CrimeSkillLevels = [1, 25, 50, 100];

    public static string Generate()
    {
        var formulas = new FormulaSet(new BalanceConfig());
        var catalog = ActivityCatalogFactory.CreateDefault();
        var output = new StringBuilder();
        output.AppendLine("NullByte progression and balance report");
        output.AppendLine("=======================================");
        output.AppendLine();
        output.AppendLine($"{nameof(BalanceConfig)} (production defaults)");
        output.AppendLine();
        WriteSkillProgression(output, catalog, formulas);
        WriteCourseSummary(output, catalog, formulas);
        WriteCrimeSummary(output, catalog, formulas);
        WriteHackingEconomySummary(output, formulas);
        WriteExecutionCapacitySummary(output);
        WriteCareerSummary(output, catalog, formulas);
        WriteBotnetInvestmentSummary(output, formulas);
        WriteCloudServerSummary(output, formulas);
        return output.ToString();
    }

    private static void WriteSkillProgression(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("SKILL PROGRESSION — HACKING");
        output.AppendLine("---------------------------");
        var algorithms = GetCourseRate(catalog, formulas, "algorithms", SkillKind.Hacking, ActivityMode.Focused);
        var algorithmsBackground = GetCourseRate(catalog, formulas, "algorithms", SkillKind.Hacking, ActivityMode.Background);
        var computerScience = GetCourseRate(catalog, formulas, "computer-science", SkillKind.Hacking, ActivityMode.Focused);
        output.AppendLine("Cumulative XP thresholds; times are incremental from the preceding milestone.");
        output.AppendLine($"{"Level",8} {"Total XP",14} {"Algorithms",14} {"Algorithms bg",16} {"Computer sci.",16}");
        var previous = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, 1);
        foreach (var level in SkillMilestones)
        {
            var experience = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, level);
            var delta = experience - previous;
            output.AppendLine(FormattableString.Invariant($"{level,8:N0} {experience,14:N0} {FormatDuration(delta / algorithms),14} {FormatDuration(delta / algorithmsBackground),16} {FormatDuration(delta / computerScience),16}"));
            previous = experience;
        }
        output.AppendLine();
    }

    private static void WriteCourseSummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("COURSES AND FACILITIES");
        output.AppendLine("---------------------");
        foreach (var facility in catalog.Facilities)
        {
            output.AppendLine($"[{facility.Name}] {facility.Kind} ({facility.ExperienceMultiplier:0.##}x XP, {facility.CostMultiplier:0.##}x cost)");
            foreach (var course in catalog.Courses.Where(c => c.Kind == facility.Kind))
            {
                var focused = formulas.Activities.CalculateClassRates(course, facility, ActivityMode.Focused);
                var background = formulas.Activities.CalculateClassRates(course, facility, ActivityMode.Background);
                output.AppendLine($"  {course.Name,-20} {focused.MoneyPerSecond,9:0.##}/s  {FormatExperience(focused.ExperiencePerSecond)} (background {background.ExperiencePerSecond.Values.Sum():0.##} XP/s)");
            }
        }
        output.AppendLine();
    }

    private static void WriteCrimeSummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("CRIMES");
        output.AppendLine("------");
        output.AppendLine("Expected money per second, including failed attempts (focused / background):");
        foreach (var crime in catalog.Crimes)
        {
            var rows = new List<string>();
            foreach (var level in CrimeSkillLevels)
            {
                var skills = CreateEqualSkills(formulas.Skills, level);
                var chance = formulas.Activities.CalculateCrimeSuccessChance(crime, skills);
                var focusedMoney = formulas.Activities.CalculateCrimeRewards(crime, ActivityMode.Focused, true).Money;
                var backgroundMoney = formulas.Activities.CalculateCrimeRewards(crime, ActivityMode.Background, true).Money;
                rows.Add($"L{level} {chance:P0}: \u0024{chance * focusedMoney / crime.DurationSeconds:0.##}/s / \u0024{chance * backgroundMoney / crime.DurationSeconds:0.##}/s");
            }
            output.AppendLine($"  {crime.Name,-20} {string.Join(" | ", rows)}");
        }
        output.AppendLine();
        output.AppendLine("Crime XP is awarded on success and failure; money is only awarded on success.");
        output.AppendLine();
    }

    private static void WriteCareerSummary(StringBuilder output, ActivityCatalog catalog, FormulaSet formulas)
    {
        output.AppendLine("CAREERS");
        output.AppendLine("-------");
        foreach (var company in catalog.Companies)
        {
            foreach (var career in company.Careers)
            {
                output.AppendLine($"[{company.Name}] {career.Name}");
                foreach (var rank in career.Ranks)
                {
                    var referenceSkills = CreateEqualSkills(formulas.Skills, 975);
                    var rates = formulas.Activities.CalculateJobRates(rank, referenceSkills, ActivityMode.Focused);
                    output.AppendLine($"  {rank.Title,-22} \u0024{rates.MoneyPerSecond,8:0.##}/s   {rates.ReputationPerSecond,6:0.##} rep/s   {FormatExperience(rates.ExperiencePerSecond)}");
                }
            }
        }
        output.AppendLine();
    }


    private static void WriteHackingEconomySummary(StringBuilder output, FormulaSet formulas)
    {
        output.AppendLine("HACKING ECONOMY — SUSTAINABLE CYCLES");
        output.AppendLine("-----------------------------------");
        output.AppendLine("Expected income from sequential hack -> grow -> weaken cycles:");
        output.AppendLine($"{"Server",-16} {"Level",5} {"Hack T",6} {"Hack %",8} {"Chance",8} {"Grow T",7} {"Weak T",7} {"Expected/s",12} {"XP/s",9}");

        var networkPath = Path.Combine(AppContext.BaseDirectory, "Data", "initial-network.json");
        var json = File.ReadAllText(networkPath);
        var definition = JsonSerializer.Deserialize<NetworkDefinition>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Initial network data could not be loaded.");

        var normalizedDefinition = definition with
        {
            Servers = definition.Servers.Select(server => server with
            {
                StartingMoney = server.MaximumMoney,
                StartingSecurity = server.MinimumSecurity,
                HasRootAccess = true
            }).ToArray()
        };
        var network = new NetworkLoader().Load(normalizedDefinition);
        var analyzer = new HackingCycleAnalyzer(formulas);

        foreach (var server in network.Servers
                     .Where(server => !server.IsCloudServer && server.Hostname != "home")
                     .OrderBy(server => server.RequiredHackingLevel))
        {
            var level = checked(server.RequiredHackingLevel * 2);
            foreach (var hackThreads in new[] { 1, 2, 4, 8 })
            {
                var result = analyzer.Analyze(server, level, hackThreads);
                var growThreads = result.CanRestoreServer ? result.GrowThreads.ToString("N0") : "n/a";
                var weakenThreads = result.CanRestoreServer ? result.WeakenThreads.ToString("N0") : "n/a";

                output.AppendLine(
                    $"{server.Hostname,-16} {level,5:N0} {hackThreads,6:N0} {result.HackFraction,7:P1} {result.HackChance,7:P1} {growThreads,7} {weakenThreads,7} \u0024{result.ExpectedMoneyPerSecond,10:0.##} {result.ExpectedHackingExperiencePerSecond,8:0.##}");
            }
        }

        output.AppendLine();
        output.AppendLine("Assumptions: server starts at maximum money and minimum security with root access; player hacking level is 2x the server requirement and remains fixed; one sequential hack is followed by the minimum grow threads needed to restore the money stolen, then the minimum weaken threads needed to restore minimum security.");
        output.AppendLine("A failed hack consumes only hack duration and awards the configured fraction of hack XP; grow and weaken are performed only after a successful hack. Expected income divides expected money per attempt by expected attempt duration, including failure probability.");
        output.AppendLine("Uses production formulas and default balance values. Excludes concurrent operations, RAM/thread availability, XP-driven level changes during a cycle, external server recovery, and time spent obtaining root access.");
        output.AppendLine();
    }

    private static void WriteExecutionCapacitySummary(StringBuilder output)
    {
        output.AppendLine("SCRIPT EXECUTION CAPACITY");
        output.AppendLine("-------------------------");

        var networkPath = Path.Combine(AppContext.BaseDirectory, "Data", "initial-network.json");
        var json = File.ReadAllText(networkPath);
        var definition = JsonSerializer.Deserialize<NetworkDefinition>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Initial network data could not be loaded.");
        var network = new NetworkLoader().Load(definition);

        // These representative scripts are compiled by the production compiler so the report
        // automatically follows the API RAM attributes and the compiler's base-cost rules.
        var ramProfiles = ScriptRamProfiles.CreateDefault();
        var analyzer = new ExecutionCapacityAnalyzer(ramProfiles);

        output.AppendLine(FormattableString.Invariant($"RAM per thread: hack-only {ramProfiles.HackOnlyRamPerThread:0.##} GB; full cycle {ramProfiles.FullCycleRamPerThread:0.##} GB."));
        output.AppendLine("Potential rooted network capacity by hacking level (no existing processes):");
        output.AppendLine($"{"Level",7} {"Hosts",7} {"RAM",9} {"Hack T",9} {"Cycle T",9}");

        foreach (var level in new[] { 1, 5, 10, 15, 20, 30, 40, 50, 65, 80, 100 })
        {
            var capacity = analyzer.Analyze(network.Servers, level);
            output.AppendLine(
                FormattableString.Invariant($"{level,7:N0} {capacity.HostCount,7:N0} {capacity.TotalAvailableRam,8:N0} GB {capacity.HackOnlyThreads,9:N0} {capacity.FullCycleThreads,9:N0}"));
        }

        output.AppendLine("Additional capacity from rooted 8 GB cloud servers, independent of network progression:");
        foreach (var count in new[] { 1, 5 })
        {
            var capacity = analyzer.Analyze([], hackingLevel: 1, cloudServerCount: count);
            output.AppendLine(
                $"  {count} cloud server(s): +{capacity.TotalAvailableRam:N0} GB, +{capacity.HackOnlyThreads:N0} hack-only threads, +{capacity.FullCycleThreads:N0} full-cycle threads");
        }

        output.AppendLine("Assumptions: a server is included when it is already rooted or the player's hacking level meets its root-access requirement; this assumes root access is obtained. Cloud servers are assumed to be 8 GB each, rooted and unused. Capacity is calculated per host, so unused RAM on one server cannot fill a partial thread on another.");
        output.AppendLine("Hack-only RAM is measured from a script calling nb.Hack. Full-cycle RAM is measured from a script calling nb.Hack, nb.Grow and nb.Weaken sequentially. Both costs come from the production compiler and include its base cost. Thread totals are theoretical maxima if all available RAM is devoted to that script type; they do not model mixed workloads or concurrent target effects.");
        output.AppendLine("The full-cycle script uses the process thread count for all three operations, as the current script API does. This capacity ceiling is not the same as the cycle table, which independently calculates minimum grow and weaken thread counts.");
        output.AppendLine();
    }

    private static void WriteBotnetInvestmentSummary(StringBuilder output, FormulaSet formulas)
    {
        output.AppendLine("BOTNET INVESTMENTS");
        output.AppendLine("------------------");
        var botnet = formulas.Botnet;
        var baseline = botnet.CalculateProduction(1, 1, 1);
        WriteInvestment(output, "First node", botnet.CalculateNodePurchaseCost(0), baseline);
        WriteInvestment(output, "Second node", botnet.CalculateNodePurchaseCost(1), baseline);
        WriteInvestment(output, "Level 1 -> 2", botnet.CalculateLevelUpgradeCost(1), botnet.CalculateProduction(2, 1, 1) - baseline);
        WriteInvestment(output, "RAM 1 -> 2", botnet.CalculateRamUpgradeCost(1), botnet.CalculateProduction(1, 2, 1) - baseline);
        WriteInvestment(output, "Core 1 -> 2", botnet.CalculateCoreUpgradeCost(1), botnet.CalculateProduction(1, 1, 2) - baseline);
        output.AppendLine();
        output.AppendLine("Simple payback assumes continuous production and collection; it ignores opportunity cost.");
        output.AppendLine();
    }

    private static void WriteCloudServerSummary(StringBuilder output, FormulaSet formulas)
    {
        output.AppendLine("CLOUD SERVERS");
        output.AppendLine("-------------");
        var cloud = formulas.CloudServers;
        output.AppendLine("Purchase cost by number already owned:");
        for (var owned = 0; owned < cloud.MaximumCount; owned++)
            output.AppendLine($"  Server {owned + 1}: \u0024{cloud.CalculateServerCost(owned):N0}");
        output.AppendLine("RAM upgrade costs:");
        for (var tier = 0; tier < CloudServerFormulas.RamTiers.Count - 1; tier++)
        {
            var current = CloudServerFormulas.RamTiers[tier];
            var next = CloudServerFormulas.RamTiers[tier + 1];
            output.AppendLine($"  {current} GB -> {next} GB: \u0024{cloud.CalculateRamUpgradeCost(current, next):N0}");
        }
        output.AppendLine();
        output.AppendLine("Cloud servers provide script capacity rather than direct income; no artificial payback period is assigned.");
    }

    private static double GetCourseRate(ActivityCatalog catalog, FormulaSet formulas, string courseName, SkillKind skill, ActivityMode mode)
    {
        var course = catalog.Courses.First(c => c.Name.Equals(courseName, StringComparison.OrdinalIgnoreCase));
        var facility = catalog.Facilities.First(f => f.Kind == course.Kind);
        var rate = formulas.Activities.CalculateClassRates(course, facility, mode).ExperiencePerSecond.GetValueOrDefault(skill);
        if (rate <= 0)
            throw new InvalidOperationException($"Course '{course.Name}' does not award {skill} experience.");
        return rate;
    }

    private static PlayerSkills CreateEqualSkills(SkillFormulas formulas, int level)
    {
        var skills = new PlayerSkills();
        var experience = formulas.CalculateExperienceForLevel(SkillKind.Hacking, level);
        foreach (var kind in Enum.GetValues<SkillKind>())
            skills.AddExperience(kind, experience);
        return skills;
    }

    private static string FormatExperience(IReadOnlyDictionary<SkillKind, double> experience)
        => string.Join(", ", experience.Select(entry => $"{entry.Key.ToString().ToLowerInvariant()} {entry.Value:0.##}/s"));

    private static void WriteInvestment(StringBuilder output, string name, double cost, double productionGain)
    {
        var payback = productionGain > 0 ? cost / productionGain : double.PositiveInfinity;
        output.AppendLine($"  {name,-18} \u0024{cost,12:N0}  +\u0024{productionGain,7:0.##}/s  {FormatDuration(payback),12} payback");
    }

    private static string FormatDuration(double seconds)
    {
        if (!double.IsFinite(seconds) || seconds < 0)
            return "n/a";
        if (seconds >= 86_400) return $"{seconds / 86_400:0.#} days";
        if (seconds >= 3_600) return $"{seconds / 3_600:0.#} hours";
        if (seconds >= 60) return $"{seconds / 60:0.#} min";
        return $"{seconds:0.#} sec";
    }
}
