using System.Collections.Immutable;

namespace NullByte.Core.Persistence;

/// <summary>
/// Immutable application-level representation of the state required to restore a game.
/// This type deliberately contains no live Domain objects or serialization-specific metadata.
/// </summary>
public sealed record GameSaveSnapshot(
    DateTimeOffset CreatedAt,
    decimal PlayerMoney,
    TimeSpan SimulationTime,
    TimeSpan AccumulatedTime,
    long SimulationTick,
    double SpeedMultiplier,
    /// <summary>Gets the total game time, including time waiting for a simulation step.</summary>
    TimeSpan ElapsedGameTime => SimulationTime + AccumulatedTime,
    ImmutableArray<GameSaveServerSnapshot> Servers,
    ImmutableArray<GameSaveConnectionSnapshot> Connections,
    string ContentId,
    string ContentVersion);

/// <summary>
/// Immutable persisted values for one server, including its stable identifier.
/// </summary>
public sealed record GameSaveServerSnapshot(
    Guid Id,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double MinimumSecurity,
    double Security,
    double RamGb,
    bool HasRootAccess);

/// <summary>
/// An undirected network connection between two stable server identifiers.
/// </summary>
public sealed record GameSaveConnectionSnapshot(Guid First, Guid Second);