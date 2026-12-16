using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

/// <summary>Delegates network discovery to the shared Core adapter.</summary>
internal sealed class ScriptNetworkApiAdapter(ScriptApiAdapter core) : IScriptNetworkApi
{
    public Task<IReadOnlyList<string>> ScanAsync(string hostname = "") =>
        core.ScanAsync(hostname);

    public Task<ScriptConnectResult> ConnectAsync(string hostname) =>
        core.ConnectAsync(hostname);
}
