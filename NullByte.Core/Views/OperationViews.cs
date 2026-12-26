using NullByte.Core.Contracts;
using System.Collections.Immutable;

namespace NullByte.Core.Views;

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
