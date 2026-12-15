namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Immutable application-facing result of a completed weaken operation.</summary>
public sealed record WeakenResult(double SecurityReduced, double SecurityAfter, string TargetHostname);
