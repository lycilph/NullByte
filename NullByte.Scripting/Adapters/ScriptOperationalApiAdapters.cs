using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

/// <summary>Delegates server-facing script calls to the shared Core adapter.</summary>
internal sealed class ScriptServerApiAdapter(ScriptApiAdapter core) : IScriptServerApi
{
    public Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1) =>
        core.HackAsync(hostname, threads);

    public Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1) =>
        core.GrowAsync(hostname, threads);

    public Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1) =>
        core.WeakenAsync(hostname, threads);

    public Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "") =>
        core.BackdoorAsync(hostname);

    public Task<ScriptNukeResult> NukeAsync(string hostname = "") =>
        core.NukeAsync(hostname);

    public Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "") =>
        core.OpenPortAsync(port, hostname);

    public Task<decimal> GetServerMoneyAvailableAsync(string hostname = "") =>
        core.GetServerMoneyAvailableAsync(hostname);

    public Task<decimal> GetServerMaxMoneyAsync(string hostname = "") =>
        core.GetServerMaxMoneyAsync(hostname);

    public Task<double> GetServerSecurityLevelAsync(string hostname = "") =>
        core.GetServerSecurityLevelAsync(hostname);

    public Task<double> GetServerMinSecurityLevelAsync(string hostname = "") =>
        core.GetServerMinSecurityLevelAsync(hostname);

    public Task<int> GetServerRequiredHackingLevelAsync(string hostname = "") =>
        core.GetServerRequiredHackingLevelAsync(hostname);

    public Task<int> GetServerNumPortsRequiredAsync(string hostname = "") =>
        core.GetServerNumPortsRequiredAsync(hostname);

    public Task<IReadOnlyList<ScriptPortStatus>> GetServerPortsAsync(string hostname = "") =>
        core.GetServerPortsAsync(hostname);

    public Task<double> GetServerMaxRamAsync(string hostname = "") =>
        core.GetServerMaxRamAsync(hostname);

    public Task<double> GetServerUsedRamAsync(string hostname = "") =>
        core.GetServerUsedRamAsync(hostname);

    public Task<bool> HasRootAccessAsync(string hostname = "") =>
        core.HasRootAccessAsync(hostname);
}

/// <summary>Delegates network discovery to the shared Core adapter.</summary>
internal sealed class ScriptNetworkApiAdapter(ScriptApiAdapter core) : IScriptNetworkApi
{
    public Task<IReadOnlyList<string>> ScanAsync(string hostname = "") =>
        core.ScanAsync(hostname);

    public Task<ScriptConnectResult> ConnectAsync(string hostname) =>
        core.ConnectAsync(hostname);
}

/// <summary>Delegates process management to the shared Core adapter.</summary>
internal sealed class ScriptProcessApiAdapter(ScriptApiAdapter core) : IScriptProcessApi
{
    public Task<int> RunAsync(string filename, params string[] args) =>
        core.RunAsync(filename, args);

    public Task<int> ExecAsync(string filename, string hostname, params string[] args) =>
        core.ExecAsync(filename, hostname, args);

    public Task<IReadOnlyList<ScriptProcessInfo>> PsAsync(string hostname = "") =>
        core.PsAsync(hostname);

    public bool Kill(int pid) => core.Kill(pid);

    public int KillAll() => core.KillAll();

    public Task<bool> ScriptRunningAsync(string filename, string hostname = "") =>
        core.ScriptRunningAsync(filename, hostname);

    public Task<double> GetScriptRamAsync(string filename, string hostname = "") =>
        core.GetScriptRamAsync(filename, hostname);
}
