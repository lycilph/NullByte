namespace NullByte.Domain.Facts;

/// <summary>
/// Stable identifiers for the gameplay fact vocabulary exposed to authored content.
/// Once referenced by shipped content, an identifier must not be renamed or reused.
/// </summary>
public static class GameFactIds
{
    public const string StatusInspected = "player.status-used";
    public const string HackCompleted = "server.hack-completed";
    public const string ServersDiscovered = "network.servers-discovered";
    public const string ServerAnalyzed = "network.server-analyzed";
    public const string ServerConnected = "network.server-connected";
    public const string RootAccessGained = "server.root-access-gained";
    public const string BackdoorInstalled = "server.backdoor-installed";
    public const string CloudServerPurchased = "cloud.server-purchased";
    public const string FileRead = "filesystem.file-read";
    public const string FileCreated = "filesystem.file-created";
    public const string BotnetNodePurchased = "botnet.node-purchased";
    public const string ActivityStarted = "activity.started";
    public const string CrimeAttemptResolved = "activity.crime-resolved";
    public const string ScriptStarted = "script.started";

    private static readonly HashSet<string> known = new(StringComparer.Ordinal)
    {
        StatusInspected,
        HackCompleted,
        ServersDiscovered,
        ServerAnalyzed,
        ServerConnected,
        RootAccessGained,
        BackdoorInstalled,
        CloudServerPurchased,
        FileRead,
        FileCreated,
        BotnetNodePurchased,
        ActivityStarted,
        CrimeAttemptResolved,
        ScriptStarted
    };

    public static bool IsKnown(string? id) => !string.IsNullOrWhiteSpace(id) && known.Contains(id);
}
