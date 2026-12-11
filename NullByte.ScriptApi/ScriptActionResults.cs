namespace NullByte.ScriptApi;

/// <summary>Immutable script-facing result of a completed grow operation.</summary>
public sealed record ScriptGrowResult(
    decimal MoneyGrown,
    double SecurityAfter,
    string TargetHostname = "");

/// <summary>Immutable script-facing result of a completed weaken operation.</summary>
public sealed record ScriptWeakenResult(
    double SecurityReduced,
    double SecurityAfter,
    string TargetHostname = "");

/// <summary>Immutable script-facing result of a completed backdoor installation.</summary>
public sealed record ScriptBackdoorResult(
    string TargetHostname = "");

/// <summary>Immutable script-facing result of a successful NUKE (root access granted).</summary>
public sealed record ScriptNukeResult(
    string TargetHostname = "");

/// <summary>Immutable script-facing result of opening a server port.</summary>
public sealed record ScriptOpenPortResult(
    string Hostname,
    string Port,
    int OpenedPorts,
    int RequiredPorts);

/// <summary>A server port and whether it is currently open.</summary>
public sealed record ScriptPortStatus(
    string Port,
    bool IsOpen);
