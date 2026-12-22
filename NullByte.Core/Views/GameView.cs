using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using NullByte.Core.Gameplay.Hardware;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record GameView(
    PlayerView Player,
    OperationsView Operations,
    ProgressionView Progression,
    NarrativeView Narrative,
    ActivityView? Activity = null,
    HardwareView? Hardware = null);

public sealed record ProgressionView(
    ImmutableArray<string> Unlocked,
    ImmutableArray<UnlockView> Unlocks = default);

public sealed record UnlockView(string Id, string Name, string Description, bool IsUnlocked);

public sealed record NarrativeView(
    ImmutableArray<NarrativeEntryView> Entries,
    ImmutableArray<DialogueSceneView> QueuedDialogueScenes = default,
    ImmutableArray<string> CompletedDialogueEntries = default,
    ImmutableArray<string> Discoveries = default);

public sealed record DialogueSceneView(
    string EntryId,
    string Title,
    string NodeId,
    string Text,
    ImmutableArray<DialogueReplyView> Replies,
    bool CanComplete);

public sealed record DialogueReplyView(string Id, string Text);

public sealed record NarrativeEntryView(
    long EntryId,
    string DefinitionId,
    string Text,
    ProgressionScope Scope,
    bool Seen);

public sealed record PlayerView(
    decimal Money,
    string CurrentServer,
    string HomeServer,
    string CurrentDirectory,
    int HackingLevel,
    double HackingExperience,
    double HackingLevelStartExperience = 0d,
    double HackingExperienceForNextLevel = 0d,
    int DiscoveredServerCount = 0,
    ImmutableArray<SkillView> Skills = default)
{
    public bool Equals(PlayerView? other) =>
        other is not null &&
        Money == other.Money &&
        CurrentServer == other.CurrentServer &&
        HomeServer == other.HomeServer &&
        CurrentDirectory == other.CurrentDirectory &&
        HackingLevel == other.HackingLevel &&
        HackingExperience.Equals(other.HackingExperience) &&
        HackingLevelStartExperience.Equals(other.HackingLevelStartExperience) &&
        HackingExperienceForNextLevel.Equals(other.HackingExperienceForNextLevel) &&
        DiscoveredServerCount == other.DiscoveredServerCount &&
        Skills.SequenceEqual(other.Skills);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Money);
        hash.Add(CurrentServer);
        hash.Add(HomeServer);
        hash.Add(CurrentDirectory);
        hash.Add(HackingLevel);
        hash.Add(HackingExperience);
        hash.Add(HackingLevelStartExperience);
        hash.Add(HackingExperienceForNextLevel);
        hash.Add(DiscoveredServerCount);
        return hash.ToHashCode();
    }
}

public sealed record SkillView(
    string Id,
    int Level,
    double Experience,
    double LevelStartExperience,
    double ExperienceForNextLevel);

public sealed record OperationsView(ImmutableArray<OperationView> Active);

public sealed record OperationView(
    long Id,
    string Type,
    string TargetHostname,
    int Threads,
    Actor Owner,
    TimeSpan Elapsed,
    TimeSpan Duration,
    double Progress);

public sealed record ActivityView(
    ActivityKind Kind,
    string CourseId,
    string FacilityId,
    ActivityMode Mode,
    TimeSpan Elapsed,
    decimal MoneySpent,
    ImmutableDictionary<string, double> ExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d,
    string CompanyId = "",
    string RankId = "",
    string CrimeId = "",
    decimal MoneyEarned = 0m,
    double CompanyReputationGained = 0d)
{
    public bool Equals(ActivityView? other) =>
        other is not null &&
        Kind == other.Kind &&
        CourseId == other.CourseId &&
        FacilityId == other.FacilityId &&
        Mode == other.Mode &&
        Elapsed == other.Elapsed &&
        MoneySpent == other.MoneySpent &&
        ExperienceGained.Count == other.ExperienceGained.Count &&
        ExperienceGained.All(pair =>
            other.ExperienceGained.TryGetValue(pair.Key, out var value) && value.Equals(pair.Value)) &&
        FactionId == other.FactionId &&
        WorkKind == other.WorkKind &&
        FactionReputationGained.Equals(other.FactionReputationGained) &&
        CompanyId == other.CompanyId &&
        RankId == other.RankId &&
        CrimeId == other.CrimeId &&
        MoneyEarned == other.MoneyEarned &&
        CompanyReputationGained.Equals(other.CompanyReputationGained);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Kind);
        hash.Add(CourseId);
        hash.Add(FacilityId);
        hash.Add(Mode);
        hash.Add(Elapsed);
        hash.Add(MoneySpent);
        hash.Add(FactionId);
        hash.Add(WorkKind);
        hash.Add(FactionReputationGained);
        return hash.ToHashCode();
    }
}
