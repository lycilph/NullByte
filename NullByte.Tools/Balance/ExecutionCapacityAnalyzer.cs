using NullByte.Core.Domain;

namespace NullByte.Tools.Balance;

/// <summary>
/// Estimates the script thread capacity of servers that are rooted or can be rooted at a given hacking level.
/// </summary>
public sealed class ExecutionCapacityAnalyzer(ScriptRamProfiles ramProfiles)
{
    private readonly ScriptRamProfiles ramProfiles = ramProfiles
        ?? throw new ArgumentNullException(nameof(ramProfiles));

    public ExecutionCapacityResult Analyze(
        IEnumerable<Server> servers,
        int hackingLevel,
        int cloudServerCount = 0,
        int cloudServerRam = 8)
    {
        ArgumentNullException.ThrowIfNull(servers);
        ArgumentOutOfRangeException.ThrowIfLessThan(hackingLevel, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(cloudServerCount);
        ArgumentOutOfRangeException.ThrowIfLessThan(cloudServerRam, 1);

        var hosts = servers
            .Where(server => server.HasRootAccess || server.RequiredHackingLevel <= hackingLevel)
            .Select(server => CreateHost(server.Hostname, server.AvailableRam))
            .ToList();

        for (var index = 0; index < cloudServerCount; index++)
            hosts.Add(CreateHost($"cloud-{index + 1}", cloudServerRam));

        return new ExecutionCapacityResult(
            hackingLevel,
            hosts.Count,
            hosts.Sum(host => host.AvailableRam),
            hosts.Sum(host => host.HackOnlyThreads),
            hosts.Sum(host => host.FullCycleThreads),
            hosts);
    }

    private ExecutionHostCapacity CreateHost(string hostname, double availableRam)
        => new(
            hostname,
            availableRam,
            CalculateThreads(availableRam, ramProfiles.HackOnlyRamPerThread),
            CalculateThreads(availableRam, ramProfiles.FullCycleRamPerThread));

    private static int CalculateThreads(double availableRam, double ramPerThread)
    {
        if (!double.IsFinite(ramPerThread) || ramPerThread <= 0)
            throw new InvalidOperationException("Script RAM costs must be finite and greater than zero.");

        return (int)Math.Floor(availableRam / ramPerThread);
    }
}

public sealed record ExecutionHostCapacity(
    string Hostname,
    double AvailableRam,
    int HackOnlyThreads,
    int FullCycleThreads);

public sealed record ExecutionCapacityResult(
    int HackingLevel,
    int HostCount,
    double TotalAvailableRam,
    int HackOnlyThreads,
    int FullCycleThreads,
    IReadOnlyList<ExecutionHostCapacity> Hosts);
