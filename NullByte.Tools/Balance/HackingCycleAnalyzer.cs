using NullByte.Core.Domain;
using NullByte.Core.Formulas;

namespace NullByte.Tools.Balance;

public sealed class HackingCycleAnalyzer
{
    private readonly FormulaSet formulas;

    public HackingCycleAnalyzer(FormulaSet formulas)
    {
        this.formulas = formulas ?? throw new ArgumentNullException(nameof(formulas));
    }

    public HackingCycleResult Analyze(Server server, int hackingLevel, int hackThreads)
    {
        ArgumentNullException.ThrowIfNull(server);
        if (hackingLevel < server.RequiredHackingLevel)
            throw new ArgumentOutOfRangeException(nameof(hackingLevel), "Hacking level must meet the server requirement.");
        if (hackThreads < 1)
            throw new ArgumentOutOfRangeException(nameof(hackThreads), "Hack thread count must be at least one.");

        var playerExperience = formulas.Skills.CalculateExperienceForLevel(SkillKind.Hacking, hackingLevel);
        var player = new Player(ServerId.New(), startingHackingExperience: playerExperience);
        var cycleStart = CloneServer(server, server.MaximumMoney, server.MinimumSecurity);

        var hackDuration = formulas.ServerOperations.CalculateHackDuration(player, cycleStart);
        var hackChance = formulas.ServerOperations.CalculateHackChance(player, cycleStart);
        var moneyPerSuccessfulHack = formulas.ServerOperations.CalculateHackAmount(player, cycleStart, hackThreads);
        var hackFraction = cycleStart.MaximumMoney > 0 ? moneyPerSuccessfulHack / cycleStart.MaximumMoney : 0.0;

        var hackSecurityIncrease = formulas.ServerOperations.CalculateHackSecurityIncrease(hackThreads);
        var moneyAfterHack = cycleStart.Money - moneyPerSuccessfulHack;
        var securityAfterHack = cycleStart.MinimumSecurity + hackSecurityIncrease;
        var serverAfterHack = CloneServer(server, moneyAfterHack, securityAfterHack);

        var growThreads = FindMinimumGrowThreads(serverAfterHack, moneyPerSuccessfulHack);
        if (growThreads is null)
        {
            return HackingCycleResult.CannotRestore(
                server.Hostname, hackingLevel, hackThreads, hackChance, hackFraction, moneyPerSuccessfulHack, hackDuration);
        }

        var growDuration = formulas.ServerOperations.CalculateGrowDuration(player, serverAfterHack);
        var growSecurityIncrease = formulas.ServerOperations.CalculateGrowSecurityIncrease(growThreads.Value);
        var securityAfterGrow = securityAfterHack + growSecurityIncrease;
        var serverAfterGrow = CloneServer(server, server.MaximumMoney, securityAfterGrow);

        var weakenPerThread = formulas.ServerOperations.CalculateWeakenSecurityDecrease();
        var weakenThreads = Math.Max(
            1,
            checked((int)Math.Ceiling((securityAfterGrow - server.MinimumSecurity) / weakenPerThread)));
        var weakenDuration = formulas.ServerOperations.CalculateWeakenDuration(player, serverAfterGrow);

        var successfulCycleDuration =
            hackDuration.TotalSeconds + growDuration.TotalSeconds + weakenDuration.TotalSeconds;
        var expectedDuration =
            hackDuration.TotalSeconds + (hackChance * (growDuration.TotalSeconds + weakenDuration.TotalSeconds));
        var expectedMoney = hackChance * moneyPerSuccessfulHack;

        var hackExperience = formulas.ServerOperations.CalculateHackingExperience(cycleStart, hackThreads);
        var growExperience = formulas.ServerOperations.CalculateHackingExperience(serverAfterHack, growThreads.Value);
        var weakenExperience = formulas.ServerOperations.CalculateHackingExperience(serverAfterGrow, weakenThreads);
        var failedHackExperience = hackExperience * formulas.ServerOperations.GetFailedHackExperienceFactor();
        var expectedExperience =
            (hackChance * (hackExperience + growExperience + weakenExperience))
            + ((1.0 - hackChance) * failedHackExperience);

        return new HackingCycleResult(
            server.Hostname, hackingLevel, hackThreads, growThreads.Value, weakenThreads,
            hackChance, hackFraction, moneyPerSuccessfulHack, expectedMoney,
            hackDuration.TotalSeconds, growDuration.TotalSeconds, weakenDuration.TotalSeconds,
            successfulCycleDuration, expectedDuration,
            expectedDuration > 0 ? expectedMoney / expectedDuration : 0,
            expectedDuration > 0 ? expectedExperience / expectedDuration : 0);
    }

    private int? FindMinimumGrowThreads(Server serverAfterHack, double moneyToRestore)
    {
        if (moneyToRestore <= 0)
            return 0;
        if (serverAfterHack.GrowthParameter <= 0)
            return null;

        var low = 1;
        var high = 1;
        while (formulas.ServerOperations.CalculateGrowthAmount(serverAfterHack, high) < moneyToRestore)
        {
            if (high == int.MaxValue)
                return null;
            high = high > int.MaxValue / 2 ? int.MaxValue : high * 2;
        }

        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (formulas.ServerOperations.CalculateGrowthAmount(serverAfterHack, middle) >= moneyToRestore)
                high = middle;
            else
                low = middle + 1;
        }

        return low;
    }

    private static Server CloneServer(Server source, double money, double security)
        => new(
            hostname: source.Hostname,
            maximumMoney: source.MaximumMoney,
            startingMoney: money,
            baseDifficulty: source.BaseDifficulty,
            minimumSecurity: source.MinimumSecurity,
            startingSecurity: security,
            requiredHackingLevel: source.RequiredHackingLevel,
            growthParameter: source.GrowthParameter,
            maximumRam: source.MaximumRam,
            hasRootAccess: source.HasRootAccess,
            id: source.Id);
}

public sealed record HackingCycleResult(
    string Server,
    int HackingLevel,
    int HackThreads,
    int GrowThreads,
    int WeakenThreads,
    double HackChance,
    double HackFraction,
    double MoneyPerSuccessfulHack,
    double ExpectedMoneyPerAttempt,
    double HackDurationSeconds,
    double GrowDurationSeconds,
    double WeakenDurationSeconds,
    double SuccessfulCycleDurationSeconds,
    double ExpectedDurationPerAttemptSeconds,
    double ExpectedMoneyPerSecond,
    double ExpectedHackingExperiencePerSecond)
{
    public bool CanRestoreServer => GrowThreads >= 0;

    public static HackingCycleResult CannotRestore(
        string server, int hackingLevel, int hackThreads, double hackChance,
        double hackFraction, double moneyPerSuccessfulHack, TimeSpan hackDuration)
        => new(
            server, hackingLevel, hackThreads, -1, -1, hackChance, hackFraction,
            moneyPerSuccessfulHack, hackChance * moneyPerSuccessfulHack,
            hackDuration.TotalSeconds, 0, 0, hackDuration.TotalSeconds,
            hackDuration.TotalSeconds,
            hackDuration.TotalSeconds > 0
                ? hackChance * moneyPerSuccessfulHack / hackDuration.TotalSeconds
                : 0,
            0);
}
