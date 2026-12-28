using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Files;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;
using ApiScriptProcessInfo = NullByte.ScriptApi.ScriptProcessInfo;
using ApiScriptProcessState = NullByte.ScriptApi.ScriptProcessState;
using CoreScriptProcessInfo = NullByte.Core.Gameplay.Scripting.ScriptProcessInfo;
using CoreScriptProcessState = NullByte.Core.Gameplay.Scripting.ScriptProcessState;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptProcessApiAdapter(ScriptApiAdapter core) : IScriptProcessApi
{
    public async Task<int> RunAsync(string filename, params string[] args)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        if (args is null)
            throw new ScriptApiException("invalid-argument", "Script arguments cannot be null.");

        core.RequireCapability(UnlockIds.ScriptsExecute);
        var runtime = RequireRuntime();
        var host = await core.ResolveDefaultHostnameAsync().ConfigureAwait(false);
        var pid = await runtime.StartChildProcessAsync(
            core.Actor,
            core.Game,
            host,
            filename,
            args,
            core.ProcessThreads,
            ChildAncestors(),
            core.CancellationToken).ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return pid;
    }

    public async Task<int> ExecAsync(string filename, string hostname, params string[] args)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        if (args is null)
            throw new ScriptApiException("invalid-argument", "Script arguments cannot be null.");
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ScriptApiException("server-not-found", "Exec requires a target hostname.");

        core.RequireCapability(UnlockIds.ScriptsExecute);
        var runtime = RequireRuntime();
        var pid = await runtime.StartChildProcessAsync(
            core.Actor,
            core.Game,
            hostname.Trim(),
            filename,
            args,
            core.ProcessThreads,
            ChildAncestors(),
            core.CancellationToken).ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return pid;
    }

    public async Task<IReadOnlyList<ApiScriptProcessInfo>> PsAsync(string hostname = "")
    {
        core.RequireCapability(UnlockIds.ScriptsInspect);
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var processes = await core.QueryAsync(new GetScriptProcessesQuery(server.ServerId)).ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return processes.IsDefaultOrEmpty
            ? []
            : processes.Select(Map).ToArray();
    }

    public bool Kill(int pid)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        core.RequireCapability(UnlockIds.ScriptsControl);
        var result = core.Game
            .SendAsync(new KillScriptProcessCommand(pid), core.Actor, core.CancellationToken)
            .GetAwaiter()
            .GetResult();
        core.CancellationToken.ThrowIfCancellationRequested();
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "command-rejected",
                result.Message ?? "The process could not be killed.");
        }

        return result.Value;
    }

    public int KillAll()
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        core.RequireCapability(UnlockIds.ScriptsControl);
        var result = core.Game
            .SendAsync(new KillAllScriptProcessesCommand(), core.Actor, core.CancellationToken)
            .GetAwaiter()
            .GetResult();
        core.CancellationToken.ThrowIfCancellationRequested();
        if (!result.IsSuccess)
        {
            throw new ScriptApiException(
                result.RejectionCode ?? "command-rejected",
                result.Message ?? "The processes could not be killed.");
        }

        return result.Value;
    }

    public async Task<bool> ScriptRunningAsync(string filename, string hostname = "")
    {
        core.RequireCapability(UnlockIds.ScriptsInspect);
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        if (!VirtualPath.TryNormalizeFile(filename, out var normalized, out _))
            return false;
        var processes = await core.QueryAsync(new GetScriptProcessesQuery(server.ServerId)).ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return !processes.IsDefaultOrEmpty &&
               processes.Any(process => string.Equals(process.Filename, normalized, StringComparison.Ordinal));
    }

    public async Task<double> GetScriptRamAsync(string filename, string hostname = "")
    {
        core.RequireCapability(UnlockIds.ScriptsInspect);
        if (string.IsNullOrWhiteSpace(filename))
            throw new ScriptApiException("invalid-argument", "A script filename is required.");
        var server = await core.ResolveServerAsync(hostname).ConfigureAwait(false);
        var runtime = RequireRuntime();
        var measured = await runtime
            .MeasureRamAsync(server.Hostname, filename, core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return measured.Succeeded ? measured.RamCost : 0d;
    }

    private IReadOnlyList<int> ChildAncestors() =>
        core.ProcessId is { } pid
            ? [.. core.AncestorPids, pid]
            : [];

    private ScriptRuntime RequireRuntime() =>
        core.Runtime ?? throw new ScriptApiException(
            "script-launch-not-available",
            "Launching other scripts is not available in this session.");

    private static ApiScriptProcessInfo Map(CoreScriptProcessInfo process) => new(
        process.Pid,
        process.Filename,
        process.Args.IsDefaultOrEmpty ? [] : process.Args.ToArray(),
        process.Threads,
        process.Hostname,
        process.State switch
        {
            CoreScriptProcessState.Running => ApiScriptProcessState.Running,
            CoreScriptProcessState.Completed => ApiScriptProcessState.Completed,
            CoreScriptProcessState.Failed => ApiScriptProcessState.Failed,
            CoreScriptProcessState.Killed => ApiScriptProcessState.Killed,
            _ => ApiScriptProcessState.Killed
        },
        process.RamCost);
}
