using NullByte.Core.Gameplay.Chronicle;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptNetworkApiAdapter(ScriptApiAdapter core) : IScriptNetworkApi
{
    public async Task<IReadOnlyList<string>> ScanAsync(string hostname = "")
    {
        var server = await core.ResolveServerAsync(hostname, UnlockIds.NetworkScan).ConfigureAwait(false);
        return server.ConnectedDiscoveredServers.IsDefaultOrEmpty
            ? []
            : server.ConnectedDiscoveredServers
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToArray();
    }

    public async Task<ScriptConnectResult> ConnectAsync(string hostname)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(hostname))
            throw new ScriptApiException("invalid-target", "A server hostname is required.");
        core.RequireCapability(UnlockIds.NetworkConnect);
        var connected = await core.SendCommandAsync(
            new NullByte.Core.Gameplay.Network.ConnectCommand(hostname.Trim()),
            "The connect command could not be completed.").ConfigureAwait(false);
        return new ScriptConnectResult(connected);
    }
}
