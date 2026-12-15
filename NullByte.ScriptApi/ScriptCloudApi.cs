namespace NullByte.ScriptApi;

/// <summary>Cloud-server management exposed through <c>nb.Cloud</c>.</summary>
public interface IScriptCloudApi
{
    /// <summary>Lists the cloud servers owned by the player.</summary>
    [RamCost(0.5)]
    Task<IReadOnlyList<ScriptCloudServerInfo>> GetServersAsync();

    /// <summary>Gets a cloud server by hostname, or null if there is none.</summary>
    [RamCost(0.2)]
    Task<ScriptCloudServerInfo?> GetServerAsync(string hostname);

    /// <summary>
    /// Gets the cost of buying a cloud server at a RAM tier (GB), or null if
    /// the maximum cloud server count is already owned. Throws
    /// <see cref="ScriptApiException"/> with code <c>invalid-ram-tier</c> for an unsupported tier.
    /// </summary>
    [RamCost(0.2)]
    Task<decimal?> GetServerCostAsync(int ram = 8);

    /// <summary>Gets the cost of the next RAM upgrade for a cloud server, or null if there is none or no next tier.</summary>
    [RamCost(0.2)]
    Task<decimal?> GetUpgradeCostAsync(string hostname);

    /// <summary>Purchases a cloud server at a RAM tier (GB, default 8). Failures are reported in the result, not thrown.</summary>
    [RamCost(1.0)]
    Task<ScriptCloudActionResult> PurchaseAsync(string hostname, int ram = 8);

    /// <summary>Upgrades a cloud server to its next RAM tier. Failures are reported in the result, not thrown.</summary>
    [RamCost(1.0)]
    Task<ScriptCloudActionResult> UpgradeAsync(string hostname);

    /// <summary>Renames a cloud server without changing its identity. Failures are reported in the result, not thrown.</summary>
    [RamCost(0.5)]
    Task<ScriptCloudActionResult> RenameAsync(string hostname, string newHostname);
}

/// <summary>One owned cloud server. UsedRam is RAM reserved by running script processes on it, or 0 when the caller lacks the scripts.inspect capability or process launcher.</summary>
public sealed record ScriptCloudServerInfo(string Hostname, double MaximumRam, double UsedRam);

/// <summary>Outcome of a cloud-server operation requested by a script. Code is the stable rejection code when Succeeded is false.</summary>
public sealed record ScriptCloudActionResult(
    bool Succeeded,
    string FailureMessage,
    decimal Cost,
    ScriptCloudServerInfo? Server,
    string Code = "");
