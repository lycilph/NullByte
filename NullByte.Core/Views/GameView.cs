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

public sealed record ProgressionView(ImmutableArray<string> Unlocked);

public sealed record NarrativeView(ImmutableArray<NarrativeEntryView> Entries);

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
    int DiscoveredServerCount = 0);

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
    double HackingExperienceGained,
    string FactionId = "",
    FactionWorkKind WorkKind = FactionWorkKind.Hacking,
    double FactionReputationGained = 0d);
