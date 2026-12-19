using NullByte.Core.Contracts;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

public sealed record GameView(PlayerView Player, OperationsView Operations);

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
