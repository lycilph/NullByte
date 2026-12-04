using NullByte.Core.Time;

namespace NullByte.Core.GameSessions;

/// <summary>
/// Immutable, presentation-safe summary of the active game session.
/// </summary>
public sealed record GameSessionSnapshot(
    DateTimeOffset CreatedAt,
    decimal PlayerMoney,
    int ServerCount,
    TimeSpan ElapsedGameTime,
    GameClockState ClockState,
    double SpeedMultiplier);
