using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptNetworkApiAdapter(ScriptApiAdapter core) : IScriptNetworkApi
{
    public async Task<IReadOnlyList<string>> ScanAsync(string hostname = "")
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        core.RequireCapability(UnlockIds.NetworkScan);
        var target = string.IsNullOrWhiteSpace(hostname)
            ? core.Game.Current.Player.CurrentServer
            : hostname.Trim();
        var overview = await core.Game
            .QueryAsync(new GetNetworkOverviewQuery(), core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        var server = overview.Servers.FirstOrDefault(item =>
            string.Equals(item.Hostname, target, StringComparison.OrdinalIgnoreCase))
            ?? throw new ScriptApiException(
                "server-not-found",
                $"Server '{target}' does not exist or has not been discovered.");
        return server.ConnectedDiscoveredServers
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
            new ConnectCommand(hostname.Trim()),
            "The connect command could not be completed.").ConfigureAwait(false);
        return new ScriptConnectResult(connected);
    }
}
