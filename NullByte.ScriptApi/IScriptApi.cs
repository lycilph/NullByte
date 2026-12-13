namespace NullByte.ScriptApi;

/// <summary>
/// The API exposed to player-authored C# scripts through the global <c>nb</c> object.
/// Implementations are supplied by the scripting host and route gameplay calls
/// through the same Core command/query pipeline as the terminal and UI
/// (direct snapshot reads, print callbacks and the in-memory process table
/// are the only exceptions).
/// </summary>
/// <remarks>
/// A <c>hostname</c> argument of <c>""</c> (the default) targets the server
/// running the current script process; for showcase/source runs without a
/// host server it targets the player's current server. An explicit hostname
/// must name a discovered server. Gameplay rejections surface as
/// <see cref="ScriptApiException"/> with a stable
/// <see cref="ScriptApiException.Code"/> — except the bool-style sub-API
/// results (botnet/cloud purchases, activity starts, crime outcomes), which
/// report failures in their result instead. Canceling the script or one of
/// its operations surfaces as <see cref="OperationCanceledException"/>.
/// </remarks>
public interface IScriptApi
{
    /// <summary>Player information (<c>nb.Player</c>).</summary>
    IScriptPlayerApi Player { get; }

    /// <summary>Virtual file system access (<c>nb.Files</c>).</summary>
    IScriptFilesApi Files { get; }

    /// <summary>Botnet management (<c>nb.Botnet</c>).</summary>
    IScriptBotnetApi Botnet { get; }

    /// <summary>Cloud-server management (<c>nb.Cloud</c>).</summary>
    IScriptCloudApi Cloud { get; }

    /// <summary>Work, study, training and crime (<c>nb.Activities</c>).</summary>
    IScriptActivitiesApi Activities { get; }

    /// <summary>Faction information (<c>nb.Factions</c>).</summary>
    IScriptFactionsApi Factions { get; }

    /// <summary>Augmentation information (<c>nb.Augmentations</c>).</summary>
    IScriptAugmentationsApi Augmentations { get; }

    /// <summary>
    /// Key/value storage local to this script process (<c>nb.Storage["target"] = "n00dles"</c>).
    /// Keys are case-sensitive. Values may be <c>null</c>, <see cref="string"/>, <see cref="bool"/>,
    /// integral numbers, finite floating-point numbers (<see cref="float"/>, <see cref="double"/> or
    /// <see cref="decimal"/>), and nested lists/dictionaries of those. A value reads back as the type
    /// it was stored as — <see cref="int"/> stays <see cref="int"/>, <see cref="long"/> stays
    /// <see cref="long"/>, <see cref="float"/>/<see cref="decimal"/> become <see cref="double"/> — so
    /// casts like <c>(int)nb.Storage["iteration"]</c> keep working after a reload. Smaller integral
    /// types (<see cref="byte"/>, <see cref="short"/>, …) read back as <see cref="int"/>. Other values, null or
    /// empty keys, and excessively deep or cyclic structures are rejected with
    /// <see cref="ScriptApiException"/>. The storage lives and dies with this process: it is saved
    /// with the process's launch record and restored when the process is restarted after a load, and
    /// it is discarded when the process finishes or is killed. Showcase runs get a throwaway
    /// in-memory dictionary that is never persisted.
    /// </summary>
    [RamCost(0.1)]
    IDictionary<string, object?> Storage { get; }

    /// <summary>
    /// Writes a value to the output of this script run (its <c>ToString()</c>,
    /// or an empty line for null).
    /// </summary>
    [RamCost(0.1)]
    void Print(object? value);

    /// <summary>Waits for the given amount of game time (pause/speed aware, cancellable).</summary>
    [RamCost(0.1)]
    Task SleepAsync(TimeSpan duration);

    /// <summary>
    /// Starts a timed hack against the target server and completes when the game operation finishes.
    /// <paramref name="threads"/> scales the attempt; for a launched process it is a
    /// minimum — the process's launch thread count applies when higher.
    /// </summary>
    [RamCost(1.7)]
    Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed grow against the target server. Thread semantics as for <see cref="HackAsync"/>.</summary>
    [RamCost(1.7)]
    Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1);

    /// <summary>Starts a timed weaken against the target server. Thread semantics as for <see cref="HackAsync"/>.</summary>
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
    /// Gets the RAM (GB) reserved by live script processes on the target server.
    /// Returns 0 when no process launcher is available (for example showcase runs
    /// composed without one).
    /// </summary>
    [RamCost(0.1)]
    Task<double> GetServerUsedRamAsync(string hostname = "");

    /// <summary>Whether the player has root access to the target server.</summary>
    [RamCost(0.1)]
    Task<bool> HasRootAccessAsync(string hostname = "");

    /// <summary>
    /// Starts a script file on the server running the current script and returns
    /// its process id, or 0 if the script could not be started. The child runs
    /// in the background with this process's launch thread count, and its
    /// output goes to the same terminal output as this script.
    /// </summary>
    [RamCost(1.0)]
    Task<int> RunAsync(string filename, params string[] args);

    /// <summary>
    /// Starts a script file on the named server and returns its process id, or
    /// 0 if the script could not be started (unknown server/file, no root
    /// access there, or not enough free RAM).
    /// </summary>
    [RamCost(1.3)]
    Task<int> ExecAsync(string filename, string hostname, params string[] args);

    /// <summary>Lists the script processes retained on the target server (default: this script's host).</summary>
    [RamCost(0.2)]
    Task<IReadOnlyList<ScriptProcessInfo>> PsAsync(string hostname = "");

    /// <summary>Requests cancellation of the named process. Returns false if no such running process.</summary>
    [RamCost(0.5)]
    bool Kill(int pid);

    /// <summary>Requests cancellation of every running process. Returns how many were killed.</summary>
    [RamCost(0.5)]
    int KillAll();

    /// <summary>Whether the named script file is currently running on the target server (default: this script's host).</summary>
    [RamCost(1.0)]
    Task<bool> ScriptRunningAsync(string filename, string hostname = "");

    /// <summary>
    /// Static RAM cost (per thread) of a script file on the target server
    /// (default: this script's host), or 0 if it cannot be measured.
    /// </summary>
    [RamCost(0.1)]
    Task<double> GetScriptRamAsync(string filename, string hostname = "");
}
