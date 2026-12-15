using System.Collections.Immutable;
using NullByte.Core.Narrative;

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
        ImmutableDictionary<string, double>? factionReputation = null)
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
        if (factionReputation is not null && factionReputation.Values.Any(value => !double.IsFinite(value) || value < 0))
            throw new ArgumentOutOfRangeException(nameof(factionReputation));

        BotnetTotalEarned = botnetTotalEarned;
        Activity = activity;
        FactionReputation = factionReputation ?? ImmutableDictionary<string, double>.Empty;
    }

    public decimal PlayerMoney { get; }
    public int DiscoveredServerCount { get; }
    public ImmutableDictionary<string, double> SkillExperience { get; }
    public ImmutableDictionary<string, int> SkillLevels { get; }
    public ImmutableArray<GameOperationView> Operations { get; }
    public double BotnetTotalEarned { get; }
    public ActivityProgressView? Activity { get; }

    /// <summary>Run-local faction reputation, which accrues continuously during faction work.</summary>
    public ImmutableDictionary<string, double> FactionReputation { get; }

    public string ProgressionMode { get; init; } = "Tutorial";
    public Guid ProgressionRunId { get; init; }
    public ImmutableArray<string> CompletedMilestoneIds { get; init; } = [];
    public ImmutableArray<string> AvailableCapabilityIds { get; init; } = [];
    public ImmutableArray<NarrativeDelivery> PendingNarrativeDeliveries { get; init; } = [];
    public ImmutableArray<string> PendingDialogueSceneIds { get; init; } = [];
    public ImmutableArray<DialogueSceneNotice> PendingDialogueSceneNotices { get; init; } = [];
}

public sealed record ActivityProgressView(string Kind, string DefinitionId, string Mode, TimeSpan Elapsed, double Progress, double MoneyEarned, double ExperienceEarned, int Attempts, int Successes, bool Repeat, string Lifecycle = "Active", double? CrimeChance = null, double? Reputation = null);

public sealed record DialogueSceneNotice(string SceneId, string Message);
