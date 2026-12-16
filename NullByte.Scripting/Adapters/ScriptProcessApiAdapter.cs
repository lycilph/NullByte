using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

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
