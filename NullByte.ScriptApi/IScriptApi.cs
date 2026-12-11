namespace NullByte.ScriptApi;

/// <summary>
/// The API exposed to player-authored C# scripts through the global <c>nb</c> object.
/// Implementations are supplied by the scripting host and route every call
/// through the same Core command/query pipeline as the terminal and UI.
/// </summary>
/// <remarks>
/// A <c>hostname</c> argument of <c>""</c> (the default) targets the player's
/// current server. An explicit hostname must name a discovered server.
/// Gameplay rejections surface as <see cref="ScriptApiException"/> with a
/// stable <see cref="ScriptApiException.Code"/>; canceling the script or one
/// of its operations surfaces as <see cref="OperationCanceledException"/>.
/// </remarks>
public interface IScriptApi
{
    /// <summary>Writes a line to the output of this script run.</summary>
    [RamCost(0.1)]
    void Print(string message);

    /// <summary>Writes a value to the output of this script run (its <c>ToString()</c>, or empty for null).</summary>
    [RamCost(0.1)]
    void Print(object? value);

    /// <summary>Waits for the given amount of game time (pause/speed aware, cancellable).</summary>
    [RamCost(0.1)]
    Task SleepAsync(TimeSpan duration);

    /// <summary>Starts a timed hack against the target server and completes when the game operation finishes.</summary>
    [RamCost(1.7)]
    Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed grow against the target server and completes when the game operation finishes.</summary>
    [RamCost(1.7)]
    Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed weaken against the target server and completes when the game operation finishes.</summary>
    [RamCost(1.7)]
    Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed backdoor installation against the target server.</summary>
    [RamCost(1.7)]
    Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "");

    /// <summary>Grants root access to the target server when its requirements are met.</summary>
    [RamCost(0.05)]
    Task<ScriptNukeResult> NukeAsync(string hostname = "");

    /// <summary>
    /// Opens a port on the target server. <paramref name="port"/> is one of
    /// <c>ssh</c>, <c>ftp</c>, <c>smtp</c>, <c>http</c> or <c>sql</c>; the matching
    /// program must be owned.
    /// </summary>
    [RamCost(0.05)]
    Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "");

    /// <summary>Returns the hostnames of the discovered neighbours of the target server.</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<string>> ScanAsync(string hostname = "");

    /// <summary>Gets the money currently available on the target server.</summary>
    [RamCost(0.1)]
    Task<decimal> GetServerMoneyAvailableAsync(string hostname = "");

    /// <summary>Gets the maximum money the target server can hold.</summary>
    [RamCost(0.1)]
    Task<decimal> GetServerMaxMoneyAsync(string hostname = "");

    /// <summary>Gets the current security level of the target server.</summary>
    [RamCost(0.1)]
    Task<double> GetServerSecurityLevelAsync(string hostname = "");

    /// <summary>Gets the minimum security level of the target server.</summary>
    [RamCost(0.1)]
    Task<double> GetServerMinSecurityLevelAsync(string hostname = "");

    /// <summary>Gets the hacking level required for the target server.</summary>
    [RamCost(0.1)]
    Task<int> GetServerRequiredHackingLevelAsync(string hostname = "");

    /// <summary>Gets how many ports must be open before the target server can be nuked.</summary>
    [RamCost(0.1)]
    Task<int> GetServerNumPortsRequiredAsync(string hostname = "");

    /// <summary>Gets the ports a server exposes and whether each of them is open.</summary>
    [RamCost(0.1)]
    Task<IReadOnlyList<ScriptPortStatus>> GetServerPortsAsync(string hostname = "");

    /// <summary>Gets the maximum RAM (GB) of the target server.</summary>
    [RamCost(0.1)]
    Task<double> GetServerMaxRamAsync(string hostname = "");

    /// <summary>
    /// Gets the RAM (GB) currently used by running scripts on the target server.
    /// Script RAM allocation tracking arrives with the process model; until then this is 0.
    /// </summary>
    [RamCost(0.1)]
    Task<double> GetServerUsedRamAsync(string hostname = "");

    /// <summary>Whether the player has root access to the target server.</summary>
    [RamCost(0.1)]
    Task<bool> HasRootAccessAsync(string hostname = "");
}
