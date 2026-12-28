using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptCloudApiAdapter(ScriptApiAdapter core) : IScriptCloudApi
{
    public async Task<IReadOnlyList<ScriptCloudServerInfo>> GetServersAsync()
    {
        var state = await GetStateAsync(UnlockIds.CloudInspect).ConfigureAwait(false);
        var result = new List<ScriptCloudServerInfo>(state.Servers.Length);
        foreach (var server in state.Servers)
            result.Add(await MapAsync(server).ConfigureAwait(false));
        return result;
    }

    public async Task<ScriptCloudServerInfo?> GetServerAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await GetStateAsync(UnlockIds.CloudInspect).ConfigureAwait(false);
        var server = Find(state, hostname);
        return server is null ? null : await MapAsync(server).ConfigureAwait(false);
    }

    public async Task<decimal?> GetServerCostAsync(int ram = 8)
    {
        var state = await GetStateAsync(UnlockIds.CloudInspect).ConfigureAwait(false);
        var index = state.RamTiers.IndexOf(ram);
        if (index < 0)
        {
            throw new ScriptApiException(
                "invalid-ram-tier",
                $"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.");
        }

        return state.PurchaseCosts[index];
    }

    public async Task<decimal?> GetUpgradeCostAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await GetStateAsync(UnlockIds.CloudInspect).ConfigureAwait(false);
        return Find(state, hostname)?.NextUpgradeCost;
    }

    public async Task<ScriptCloudActionResult> PurchaseAsync(string hostname, int ram = 8)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return Failed("A hostname is required.", "invalid-argument");

        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        if (!state.RamTiers.Contains(ram))
        {
            return Failed(
                $"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.",
                "invalid-ram-tier");
        }

        try
        {
            var result = await core.SendCommandAsync(
                new PurchaseCloudServerCommand(hostname.Trim(), ram),
                "The cloud server purchase could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true,
                string.Empty,
                result.Cost,
                await MapResultAsync(result).ConfigureAwait(false));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptCloudActionResult> UpgradeAsync(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return Failed("A hostname is required.", "invalid-argument");
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SendCommandAsync(
                new UpgradeCloudServerCommand(server.ServerId),
                "The cloud server upgrade could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true,
                string.Empty,
                result.Cost,
                await MapResultAsync(result).ConfigureAwait(false));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptCloudActionResult> RenameAsync(string hostname, string newHostname)
    {
        if (string.IsNullOrWhiteSpace(newHostname))
            return Failed("A new hostname is required.", "invalid-argument");
        if (string.IsNullOrWhiteSpace(hostname))
            return Failed("A hostname is required.", "invalid-argument");
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SendCommandAsync(
                new RenameCloudServerCommand(server.ServerId, newHostname.Trim()),
                "The cloud server rename could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true,
                string.Empty,
                result.Cost,
                await MapResultAsync(result).ConfigureAwait(false));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    private Task<CloudServersQueryResult> GetStateAsync(string requiredCapability) =>
        core.QueryAsync(new GetCloudServersQuery(), requiredCapability);

    private async Task<CloudServerQueryResult?> FindAsync(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return null;
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        return Find(state, hostname);
    }

    private static CloudServerQueryResult? Find(CloudServersQueryResult state, string hostname) =>
        state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));

    private async Task<ScriptCloudServerInfo> MapAsync(CloudServerQueryResult server) =>
        new(server.Hostname, server.RamGb, await UsedRamAsync(server.ServerId).ConfigureAwait(false));

    private async Task<ScriptCloudServerInfo> MapResultAsync(CloudServerResult result) =>
        new(result.Hostname, result.RamGb, await UsedRamAsync(result.ServerId).ConfigureAwait(false));

    private async Task<double> UsedRamAsync(ServerId serverId)
    {
        if (!core.HasCapability(UnlockIds.ScriptsInspect))
            return 0d;
        return await core.QueryAsync(new GetServerUsedRamQuery(serverId)).ConfigureAwait(false);
    }

    private static ScriptCloudActionResult Failed(string message, string code = "") =>
        new(false, message, 0m, null, code);
}
