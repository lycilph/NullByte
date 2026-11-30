using NullByte.Core.Configuration;
using NullByte.Core.Domain;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

/// <summary>
/// Simulates a single target using the production server-operation and skill formulas.
/// Hack outcomes are probability-weighted, making results deterministic and repeatable.
/// </summary>
public sealed class HackingProgressionSimulator
{
    private readonly ServerOperationFormulas operations;
    private readonly SkillFormulas skills;

    public HackingProgressionSimulator(BalanceConfig balance)
    {
        ArgumentNullException.ThrowIfNull(balance);
        skills = new SkillFormulas(balance);
        operations = new ServerOperationFormulas(balance, skills);
    }

    public HackingProgressionResult Run(HackingProgressionScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        ValidateScenario(scenario);

        var homeId = ServerId.New();
        var player = new Player(
            homeId,
            scenario.InitialMoney,
            scenario.InitialHackingExperience);
        var targetMoney = scenario.Target.StartingMoney;
        var targetSecurity = scenario.Target.StartingSecurity;
        var elapsed = TimeSpan.Zero;
        var hacks = 0;
        var grows = 0;
        var weakens = 0;
        var snapshots = new List<HackingProgressionSnapshot>();
        var nextSnapshot = scenario.SampleInterval;
        var stopReason = HackingProgressionStopReason.DurationReached;

        AddSnapshot();

        while (elapsed < scenario.Duration)
        {
            var hackServer = CreateTarget(scenario.Target, targetMoney, targetSecurity);
            var hackingLevel = skills.CalculateLevel(
                SkillKind.Hacking,
                player.Skills.GetExperience(SkillKind.Hacking));

            if (hackingLevel < scenario.Target.RequiredHackingLevel)
            {
                stopReason = HackingProgressionStopReason.TargetLocked;
                break;
            }

            var hackDuration = operations.CalculateHackDuration(player, hackServer);
            if (!CanComplete(hackDuration))
                break;

            var chance = operations.CalculateHackChance(player, hackServer);
            var amountOnSuccess = operations.CalculateHackAmount(player, hackServer);

            if (scenario.Strategy == HackingProgressionStrategy.HackGrowWeaken &&
                !CanCompleteFullCycle(hackServer, hackDuration, chance, amountOnSuccess))
                break;

            player.AddMoney(chance * amountOnSuccess);
            targetMoney = Math.Max(0, targetMoney - chance * amountOnSuccess);
            targetSecurity += chance * operations.CalculateHackSecurityIncrease();
            AddHackingExperience(
                player,
                operations.CalculateHackingExperience(hackServer) *
                (chance + ((1.0 - chance) * operations.GetFailedHackExperienceFactor())));
            elapsed += hackDuration;
            hacks++;

            if (scenario.Strategy == HackingProgressionStrategy.HackGrowWeaken)
            {
                var growServer = CreateTarget(scenario.Target, targetMoney, targetSecurity);
                var growDuration = operations.CalculateGrowDuration(player, growServer);
                targetMoney = Math.Min(
                    scenario.Target.MaximumMoney,
                    targetMoney + operations.CalculateGrowthAmount(growServer));
                targetSecurity += operations.CalculateGrowSecurityIncrease();
                AddHackingExperience(player, operations.CalculateHackingExperience(growServer));
                elapsed += growDuration;
                grows++;

                var weakenServer = CreateTarget(scenario.Target, targetMoney, targetSecurity);
                var weakenDuration = operations.CalculateWeakenDuration(player, weakenServer);
                targetSecurity = Math.Max(
                    scenario.Target.MinimumSecurity,
                    targetSecurity - operations.CalculateWeakenSecurityDecrease());
                AddHackingExperience(player, operations.CalculateHackingExperience(weakenServer));
                elapsed += weakenDuration;
                weakens++;
            }

            if (elapsed >= nextSnapshot)
            {
                AddSnapshot();
                nextSnapshot = elapsed + scenario.SampleInterval;
            }

            if (scenario.Strategy == HackingProgressionStrategy.HackOnly && targetMoney <= 1e-9)
            {
                stopReason = HackingProgressionStopReason.TargetDepleted;
                break;
            }
        }

        if (snapshots[^1].Elapsed != elapsed)
            AddSnapshot();

        return new HackingProgressionResult(scenario, snapshots, elapsed, stopReason);

        bool CanComplete(TimeSpan operationDuration)
            => operationDuration > TimeSpan.Zero && elapsed + operationDuration <= scenario.Duration;

        bool CanCompleteFullCycle(
            Server hackServer,
            TimeSpan hackDuration,
            double chance,
            double amountOnSuccess)
        {
            var projectedMoney = Math.Max(0, targetMoney - chance * amountOnSuccess);
            var projectedSecurity = targetSecurity + chance * operations.CalculateHackSecurityIncrease();
            var projectedHackServer = CreateTarget(scenario.Target, projectedMoney, projectedSecurity);
            var growDuration = operations.CalculateGrowDuration(player, projectedHackServer);
            var grownMoney = Math.Min(
                scenario.Target.MaximumMoney,
                projectedMoney + operations.CalculateGrowthAmount(projectedHackServer));
            var grownSecurity = projectedSecurity + operations.CalculateGrowSecurityIncrease();
            var projectedGrowServer = CreateTarget(scenario.Target, grownMoney, grownSecurity);
            var weakenDuration = operations.CalculateWeakenDuration(player, projectedGrowServer);
            var remainingDuration = scenario.Duration - elapsed;

            return growDuration > TimeSpan.Zero &&
                weakenDuration > TimeSpan.Zero &&
                hackDuration + growDuration + weakenDuration <= remainingDuration;
        }

        void AddSnapshot()
        {
            var experience = player.Skills.GetExperience(SkillKind.Hacking);
            snapshots.Add(new HackingProgressionSnapshot(
                elapsed,
                player.Money,
                targetMoney,
                targetSecurity,
                experience,
                skills.CalculateLevel(SkillKind.Hacking, experience),
                hacks,
                grows,
                weakens));
        }
    }

    private static Server CreateTarget(HackingTarget target, double money, double security)
        => new(
            target.Hostname,
            target.MaximumMoney,
            Math.Clamp(money, 0, target.MaximumMoney),
            target.BaseDifficulty,
            target.MinimumSecurity,
            Math.Max(target.MinimumSecurity, security),
            target.RequiredHackingLevel,
            target.GrowthParameter,
            maximumRam: 0,
            hasRootAccess: true);

    private static void AddHackingExperience(Player player, double amount)
        => player.Skills.AddExperience(SkillKind.Hacking, amount);

    private static void ValidateScenario(HackingProgressionScenario scenario)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scenario.Name);
        ArgumentNullException.ThrowIfNull(scenario.Target);

        if (scenario.Strategy is not HackingProgressionStrategy.HackOnly and not HackingProgressionStrategy.HackGrowWeaken)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Unsupported hacking strategy.");
        if (scenario.Duration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Duration must be positive.");
        if (scenario.SampleInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Sample interval must be positive.");
        if (!double.IsFinite(scenario.InitialMoney) || scenario.InitialMoney < 0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Initial money must be finite and non-negative.");
        if (!double.IsFinite(scenario.InitialHackingExperience) || scenario.InitialHackingExperience < 0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Initial hacking experience must be finite and non-negative.");

        var target = scenario.Target;
        if (string.IsNullOrWhiteSpace(target.Hostname))
            throw new ArgumentException("Target hostname cannot be empty.", nameof(scenario));
        if (!double.IsFinite(target.MaximumMoney) || target.MaximumMoney < 0 ||
            !double.IsFinite(target.StartingMoney) || target.StartingMoney < 0 ||
            target.StartingMoney > target.MaximumMoney)
            throw new ArgumentException("Target money values must be finite and within the maximum.", nameof(scenario));
        if (!double.IsFinite(target.MinimumSecurity) || target.MinimumSecurity <= 0 ||
            !double.IsFinite(target.StartingSecurity) || target.StartingSecurity < target.MinimumSecurity)
            throw new ArgumentException("Target security values must be finite and starting security cannot be below minimum.", nameof(scenario));
        if (!double.IsFinite(target.BaseDifficulty) || target.BaseDifficulty < target.MinimumSecurity)
            throw new ArgumentException("Target base difficulty must be finite and at least minimum security.", nameof(scenario));
        if (target.RequiredHackingLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Required hacking level must be at least one.");
        if (!double.IsFinite(target.GrowthParameter) || target.GrowthParameter < 0)
            throw new ArgumentOutOfRangeException(nameof(scenario), "Growth parameter must be finite and non-negative.");
    }
}
