namespace NullByte.ScriptApi;

/// <summary>Server actions, information and access checks exposed as <c>nb.Server</c>.</summary>
public interface IScriptServerApi
{
    /// <summary>Starts a timed hack against the target server. For launched processes, requested threads are a minimum.</summary>
    [RamCost(1.7)]
    Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed grow against the target server. Thread semantics are as for <see cref="HackAsync"/>.</summary>
    [RamCost(1.7)]
    Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed weaken against the target server. Thread semantics are as for <see cref="HackAsync"/>.</summary>
    [RamCost(1.7)]
    Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed backdoor installation against the target server.</summary>
    [RamCost(1.7)]
    Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "");

    /// <summary>Grants root access to the target server when its requirements are met.</summary>
    [RamCost(0.05)]
    Task<ScriptNukeResult> NukeAsync(string hostname = "");

    /// <summary>Opens a port on the target server. The matching program must be owned.</summary>
    [RamCost(0.05)]
    Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "");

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

    /// <summary>Gets the RAM (GB) reserved by live script processes on the target server. Returns 0 when no process launcher is available.</summary>
    [RamCost(0.1)]
    Task<double> GetServerUsedRamAsync(string hostname = "");

    /// <summary>Whether the player has root access to the target server.</summary>
    [RamCost(0.1)]
    Task<bool> HasRootAccessAsync(string hostname = "");
}
