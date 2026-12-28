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
            new HackCommand(threads, TargetOrNull(hostname)),
            static (started, gameEvent) =>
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
            new GrowCommand(threads, TargetOrNull(hostname)),
            static (started, gameEvent) =>
            {
                var grow = (GrowCompleted)gameEvent;
                return new ScriptGrowResult(grow.MoneyGrown, grow.SecurityAfter, grow.TargetHostname);
            });

    public Task<ScriptWeakenResult> WeakenAsync(string hostname = "", int threads = 1) =>
        core.RunOperationAsync(
            new WeakenCommand(threads, TargetOrNull(hostname)),
            static (started, gameEvent) =>
            {
                var weaken = (WeakenCompleted)gameEvent;
                return new ScriptWeakenResult(
                    weaken.SecurityReduced,
                    weaken.SecurityAfter,
                    weaken.TargetHostname);
            });

    public Task<ScriptBackdoorResult> BackdoorAsync(string hostname = "") =>
        core.RunOperationAsync(
            new BackdoorCommand(TargetOrNull(hostname)),
            static (started, gameEvent) =>
            {
                var backdoor = (BackdoorCompleted)gameEvent;
                return new ScriptBackdoorResult(backdoor.TargetHostname);
            });

    public async Task<ScriptNukeResult> NukeAsync(string hostname = "")
    {
        var result = await core.SendCommandAsync(
            new NukeCommand(TargetOrNull(hostname)),
            "The nuke command could not be completed.").ConfigureAwait(false);
        return new ScriptNukeResult(result.Hostname);
    }

    public async Task<ScriptOpenPortResult> OpenPortAsync(string port, string hostname = "")
    {
        if (!TryParsePort(port, out var parsed))
            throw new ScriptApiException("unknown-port", $"Unknown port '{port}'.");

        var result = await core.SendCommandAsync(
            new OpenServerPortCommand(parsed, TargetOrNull(hostname)),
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
        return await core.Game
            .QueryAsync(new GetServerUsedRamQuery(server.ServerId), core.CancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> HasRootAccessAsync(string hostname = "") =>
        (await ResolveServerAsync(hostname).ConfigureAwait(false)).HasRootAccess;

    private async Task<ServerDetailsQueryResult> ResolveServerAsync(string hostname)
    {
        core.CancellationToken.ThrowIfCancellationRequested();
        core.RequireCapability(UnlockIds.NetworkInspect);
        var target = string.IsNullOrWhiteSpace(hostname)
            ? core.Game.Current.Player.CurrentServer
            : hostname.Trim();
        var details = await core.Game
            .QueryAsync(new GetServerDetailsQuery(target), core.CancellationToken)
            .ConfigureAwait(false);
        core.CancellationToken.ThrowIfCancellationRequested();
        return details ?? throw new ScriptApiException(
            "server-not-found",
            $"Server '{target}' does not exist or has not been discovered.");
    }

    private static string? TargetOrNull(string? hostname) =>
        string.IsNullOrWhiteSpace(hostname) ? null : hostname.Trim();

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
