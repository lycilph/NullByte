using System.Collections.Immutable;
using NullByte.Domain.Networking;

namespace NullByte.Core.Persistence;

/// <summary>
/// Immutable application-level representation of the state required to restore a game.
/// This type deliberately contains no live Domain objects or serialization-specific metadata.
/// </summary>
public sealed record GameSaveSnapshot(
    DateTimeOffset CreatedAt,
    decimal PlayerMoney,
    TimeSpan ElapsedGameTime,
    double SpeedMultiplier,
    ImmutableArray<GameSaveServerSnapshot> Servers,
    ImmutableArray<GameSaveConnectionSnapshot> Connections);

/// <summary>
/// Immutable persisted values for one server. The stable domain identity is retained.
/// </summary>
public sealed record GameSaveServerSnapshot(
    ServerId Id,
    string Hostname,
    decimal Money,
    decimal MaximumMoney,
    double MinimumSecurity,
    double Security,
    double RamGb,
    bool HasRootAccess);

/// <summary>
/// An undirected network connection between two stable server identities.
/// </summary>
public sealed record GameSaveConnectionSnapshot(ServerId First, ServerId Second);
