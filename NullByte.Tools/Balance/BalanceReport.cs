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
            output.AppendLine($"{level,8} {experience,14:N0} {FormatDuration(delta / algorithms),14} {FormatDuration(delta / algorithmsBackground),16} {FormatDuration(delta / computerScience),16}");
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
                    var rates = formulas.Activities.CalculateJobRates(rank, ActivityMode.Focused);
                    output.AppendLine($"  {rank.Title,-22} \u0024{rates.MoneyPerSecond,8:0.##}/s   {rates.ReputationPerSecond,6:0.##} rep/s   {FormatExperience(rates.ExperiencePerSecond)}");
                }
            }
        }
        output.AppendLine();
    }


    private static void WriteHackingEconomySummary(StringBuilder output, FormulaSet formulas)
    {
        output.AppendLine("HACKING ECONOMY — INITIAL NETWORK");
        output.AppendLine("---------------------------------");
        output.AppendLine("One-thread expected gross money yield at twice each server's required hacking level:");
        output.AppendLine($"{"Server",-18} {"Level",7} {"Chance",9} {"Hack",12} {"Duration",10} {"Expected/s",12}");

        var networkPath = Path.Combine(AppContext.BaseDirectory, "Data", "initial-network.json");
        var json = File.ReadAllText(networkPath);
        var definition = JsonSerializer.Deserialize<NetworkDefinition>(
            json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
            ?? throw new InvalidDataException("Initial network data could not be loaded.");

        // Compare servers in a normalized state: fully funded, at minimum security,
        // and with root access already obtained. This isolates the hacking formulas
        // from the time and effort needed to prepare a server.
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

        foreach (var server in network.Servers
                     .Where(server => !server.IsCloudServer && server.Hostname != "home")
                     .OrderBy(server => server.RequiredHackingLevel))
        {
            var level = checked(server.RequiredHackingLevel * 2);
            var experience = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, level);
            var player = new Player(ServerId.New(), startingHackingExperience: experience);
            var chance = formulas.ServerOperations.CalculateHackChance(player, server);
            var amount = formulas.ServerOperations.CalculateHackAmount(player, server);
            var duration = formulas.ServerOperations.CalculateHackDuration(player, server);
            var expectedPerSecond = duration.TotalSeconds > 0
                ? chance * amount / duration.TotalSeconds
                : 0;

            output.AppendLine(
                $"{server.Hostname,-18} {level,7:N0} {chance,8:P1} ${amount,11:N0} {FormatDuration(duration.TotalSeconds),10} ${expectedPerSecond,10:0.##}/s");
        }

        output.AppendLine();
        output.AppendLine("Assumptions: each server starts at maximum money and minimum security; root access is already available; player hacking level is 2x the server requirement; one thread; production formulas and default balance values.");
        output.AppendLine("This is the expected value of a single hack divided by its duration, not sustainable long-run income. It excludes grow/weaken preparation, security drift, server depletion, and money regeneration.");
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