using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Network;
using NullByte.Core.Gameplay.Operations;
using NullByte.Core.Gameplay.Scripting;
using NullByte.ScriptApi;

namespace NullByte.Scripting.Adapters;

internal sealed class ScriptServerApiAdapter(ScriptApiAdapter core) : IScriptServerApi
{
    public Task<ScriptHackResult> HackAsync(string hostname = "", int threads = 1) =>
        core.RunOperationAsync(
            new HackCommand(core.EffectiveThreads(threads), core.TargetOrNull(hostname)),
            static (_, gameEvent) =>
            {
                var hack = (HackCompleted)gameEvent;
                return new ScriptHackResult(
                    hack.Succeeded,
                    hack.MoneyStolen,
                    hack.SecurityAfter,
                    hack.TargetHostname);
            });

    public Task<ScriptGrowResult> GrowAsync(string hostname = "", int threads = 1) =>
        core.RunOperationAsync(
            new GrowCommand(core.EffectiveThreads(threads), core.TargetOrNull(hostname)),
            static (_, gameEvent) =>
            {
                var grow = (GrowCompleted)gameEvent;
                return new ScriptGrowResult(grow.MoneyGrown, grow.SecurityAfter, grow.TargetHostname);
            });

    public Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1) =>
        core.RunOperationAsync(
            new WeakenCommand(core.EffectiveThreads(threads), core.TargetOrNull(hostname)),
            static (_, gameEvent) =>
            {
                var weaken = (WeakenCompleted)gameEvent;
                return new ScriptWeakenResult(
                    weaken.SecurityReduced,
                    weaken.SecurityAfter,
                    weaken.TargetHostname);
            });

    public Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "") =>
        core.RunOperationAsync(
            new BackdoorCommand(core.TargetOrNull(hostname)),
            static (_, gameEvent) =>
            {
                var backdoor = (BackdoorCompleted)gameEvent;
                return new ScriptBackdoorResult(backdoor.TargetHostname);
            });

    public async Task<ScriptNukeResult> NukeAsync(string hostname = "")
    {
        var result = await core.SendCommandAsync(
            new NukeCommand(core.TargetOrNull(hostname)),
            "The nuke command could not be completed.").ConfigureAwait(false);
        return new ScriptNukeResult(result.Hostname);
    }

    public async Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "")
    {
        if (!TryParsePort(port, out var parsed))
            throw new ScriptApiException("unknown-port", $"Unknown port '{port}'.");

        var result = await core.SendCommandAsync(
            new OpenServerPortCommand(parsed, core.TargetOrNull(hostname)),
            "The open-port command could not be completed.").ConfigureAwait(false);
        return new ScriptOpenPortResult(
            result.Hostname,
            result.Port.ToString().ToLowerInvariant(),
            result.OpenedPorts,
            result.RequiredPorts);
    }

    public async Task<decimal> GetServerMoneyAvailableAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).Money;

    public async Task<decimal> GetServerMaxMoneyAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).MaximumMoney;

    public async Task<double> GetServerSecurityLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).Security;

    public async Task<double> GetServerMinSecurityLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).MinimumSecurity;

    public async Task<int> GetServerRequiredHackingLevelAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RequiredHackingLevel;

    public async Task<int> GetServerNumPortsRequiredAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RequiredPorts;

    public async Task<IReadOnlyList<ScriptPortStatus>> GetServerPortsAsync(string hostname = "")
    {
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        var open = server.OpenPorts.IsDefaultOrEmpty
            ? []
            : server.OpenPorts.ToHashSet();
        return server.SupportedPorts.IsDefaultOrEmpty
            ? []
            : server.SupportedPorts
                .Select(port => new ScriptPortStatus(
                    port.ToString().ToLowerInvariant(),
                    open.Contains(port)))
                .ToArray();
    }

    public async Task<double> GetServerMaxRamAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).RamGb;

    public async Task<double> GetServerUsedRamAsync(string hostname = "")
    {
        core.RequireCapability(UnlockIds.ScriptsInspect);
        var server = await ResolveServerAsync(hostname).ConfigureAwait(false);
        return await core.QueryAsync(new GetServerUsedRamQuery(server.ServerId)).ConfigureAwait(false);
    }

    public async Task<bool> HasRootAccessAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).HasRootAccess;

    private Task<ServerDetailsQueryResult> ResolveServerAsync(string hostname) =>
        core.ResolveServerAsync(hostname, UnlockIds.NetworkInspect);

    private static bool TryParsePort(string? port, out ServerPort parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(port))
            return false;
        foreach (var candidate in Enum.GetValues<ServerPort>())
        {
            if (string.Equals(candidate.ToString(), port.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                parsed = candidate;
                return true;
            }
        }

        return false;
    }
}
