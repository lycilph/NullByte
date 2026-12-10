using System.Collections.Immutable;

namespace NullByte.Core.GameRuntime.Views;

/// <summary>
/// Immutable projection of frequently changing game state.
/// Stable world data is obtained through purpose-specific queries instead.
/// </summary>
public sealed record GameDynamicView
{
    public GameDynamicView(
        decimal playerMoney,
        int discoveredServerCount,
        ImmutableDictionary<string, double> skillExperience,
        ImmutableDictionary<string, int> skillLevels,
        ImmutableArray<GameOperationView> operations,
        double botnetTotalEarned = 0,
        ActivityProgressView? activity = null,
        TerminalLocationView? terminalLocation = null)
    {
        if (playerMoney < 0) throw new ArgumentOutOfRangeException(nameof(playerMoney));
        if (discoveredServerCount < 0) throw new ArgumentOutOfRangeException(nameof(discoveredServerCount));
        if (!double.IsFinite(botnetTotalEarned) || botnetTotalEarned < 0)
            throw new ArgumentOutOfRangeException(nameof(botnetTotalEarned));
        if (skillExperience is null) throw new ArgumentNullException(nameof(skillExperience));
        if (skillLevels is null) throw new ArgumentNullException(nameof(skillLevels));
        if (operations.IsDefault) throw new ArgumentException("The operation collection must be initialized.", nameof(operations));

        PlayerMoney = playerMoney;
        DiscoveredServerCount = discoveredServerCount;
        SkillExperience = skillExperience;
        SkillLevels = skillLevels;
        Operations = operations;
        BotnetTotalEarned = botnetTotalEarned;
        Activity = activity;
        TerminalLocation = terminalLocation;
    }

    public decimal PlayerMoney { get; }
    public int DiscoveredServerCount { get; }
    public ImmutableDictionary<string, double> SkillExperience { get; }
    public ImmutableDictionary<string, int> SkillLevels { get; }
    public ImmutableArray<GameOperationView> Operations { get; }
    public double BotnetTotalEarned { get; }
    public ActivityProgressView? Activity { get; }
    public TerminalLocationView? TerminalLocation { get; }
}

public sealed record ActivityProgressView(string Kind, string DefinitionId, string Mode, TimeSpan Elapsed, double Progress, double MoneyEarned, double ExperienceEarned, int Attempts, int Successes, bool Repeat, string Lifecycle = "Active", double? CrimeChance = null, double? Reputation = null);

public sealed record TerminalLocationView(string Hostname, string CurrentDirectory, bool HasRootAccess);
