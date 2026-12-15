namespace NullByte.Core.Gameplay.ServerActions;

/// <summary>Immutable application-facing result of a completed backdoor installation.</summary>
public sealed record BackdoorResult(string TargetHostname);
