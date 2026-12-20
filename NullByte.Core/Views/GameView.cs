using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Progression;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record GameView(
    PlayerView Player,
    OperationsView Operations,
    ProgressionView Progression,
    NarrativeView Narrative);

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
    double HackingExperience);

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
