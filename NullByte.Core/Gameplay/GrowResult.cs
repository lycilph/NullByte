namespace NullByte.Core.Gameplay;

/// <summary>Immutable application-facing result of a completed grow operation.</summary>
public sealed record GrowResult(decimal MoneyGrown, double SecurityAfter, string TargetHostname);
