using NullByte.Core.Gameplay.CloudServers;
using NullByte.Core.GameRuntime.Queries;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptCloudApiAdapter(ScriptApiAdapter core) : IScriptCloudApi
{
    public async Task<IReadOnlyList<ScriptCloudServerInfo>> GetServersAsync()
    {
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        return state.Servers.Select(Map).ToArray();
    }

    public async Task<ScriptCloudServerInfo?> GetServerAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var server = state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
        return server is null ? null : Map(server);
    }

    public async Task<decimal?> GetServerCostAsync(int ram = 8)
    {
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var index = state.RamTiers.IndexOf(ram);
        if (index < 0)
            throw new ScriptApiException("invalid-ram-tier", $"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.");
        return state.PurchaseCosts[index];
    }

    public async Task<decimal?> GetUpgradeCostAsync(string hostname)
    {
        hostname = ScriptNameMatching.RequireName(hostname, "hostname");
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        var server = state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
        return server?.NextUpgradeCost;
    }

    public async Task<ScriptCloudActionResult> PurchaseAsync(string hostname, int ram = 8)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return Failed("A hostname is required.", "invalid-argument");
        try
        {
            var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
            if (!state.RamTiers.Contains(ram))
                return Failed($"RAM tier {ram}GB is not supported. Supported tiers: {string.Join(", ", state.RamTiers)}GB.", "invalid-ram-tier");

            var result = await core.SubmitAsync(
                new PurchaseCloudServerCommand(hostname.Trim(), ram),
                "The cloud server purchase could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, UsedRamOrZero(core, result.ServerId)));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    public async Task<ScriptCloudActionResult> UpgradeAsync(string hostname)
    {
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SubmitAsync(
                new UpgradeCloudServerCommand(server.Id),
                "The cloud server upgrade could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, UsedRamOrZero(core, result.ServerId)));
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
        var server = await FindAsync(hostname).ConfigureAwait(false);
        if (server is null)
            return Failed($"Unknown cloud server: '{hostname}'.", "server-not-found");

        try
        {
            var result = await core.SubmitAsync(
                new RenameCloudServerCommand(server.Id, newHostname.Trim()),
                "The cloud server rename could not be completed.").ConfigureAwait(false);
            return new ScriptCloudActionResult(
                true, string.Empty, result.Cost,
                new ScriptCloudServerInfo(result.Hostname, result.RamGb, UsedRamOrZero(core, result.ServerId)));
        }
        catch (ScriptApiException exception)
        {
            return Failed(exception.Message, exception.Code);
        }
    }

    private async Task<CloudServerView?> FindAsync(string hostname)
    {
        if (string.IsNullOrWhiteSpace(hostname))
            return null;
        var state = await core.QueryAsync(new GetCloudServersQuery()).ConfigureAwait(false);
        return state.Servers.FirstOrDefault(item => ScriptNameMatching.Matches(item.Hostname, hostname));
    }

    private ScriptCloudServerInfo Map(CloudServerView server) =>
        new(server.Hostname, server.RamGb, UsedRamOrZero(core, server.Id));

    /// <summary>
    /// Used RAM by server identity (rename-safe). Process RAM is only exposed when
    /// the script also has the process-inspection capability.
    /// </summary>
    private static double UsedRamOrZero(ScriptApiAdapter core, Guid serverId)
    {
        if (!core.HasCapability("scripts.inspect"))
            return 0;

        try
        {
            return core.RequireLauncher().GetUsedRam(serverId);
        }
        catch (ScriptApiException)
        {
            return 0;
        }
    }

    private static ScriptCloudActionResult Failed(string message, string code = "") =>
        new(false, message, 0m, null, code);
}
