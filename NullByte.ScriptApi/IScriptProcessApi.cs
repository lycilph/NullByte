namespace NullByte.ScriptApi;

/// <summary>Script process launching, inspection and control exposed as <c>nb.Process</c>.</summary>
public interface IScriptProcessApi
{
    /// <summary>Starts a script file on this script's host and returns its process id, or 0 if it could not be started.</summary>
    [RamCost(1.0)]
    Task<int> RunAsync(string filename, params string[] args);

    /// <summary>Starts a script file on the named server and returns its process id, or 0 if it could not be started.</summary>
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

    /// <summary>Static RAM cost (per thread) of a script file on the target server, or 0 if it cannot be measured.</summary>
    [RamCost(0.1)]
    Task<double> GetScriptRamAsync(string filename, string hostname = "");
}
