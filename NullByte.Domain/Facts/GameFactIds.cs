namespace NullByte.Domain.Facts;

/// <summary>
/// Stable identifiers for the gameplay fact vocabulary exposed to authored content.
/// Once referenced by shipped content, an identifier must not be renamed or reused.
/// </summary>
public static class GameFactIds
{
    public const string HackCompleted = "hack.completed";
    public const string ServerDiscovered = "server.discovered";
    public const string ServerAnalyzed = "server.analyzed";
    public const string ServerConnected = "server.connected";
    public const string RootAccessGained = "server.root-access-gained";
    public const string BackdoorInstalled = "server.backdoor-installed";
    public const string CloudServerPurchased = "cloud-server.purchased";
    public const string FileRead = "file.read";
    public const string FileCreated = "file.created";
    public const string BotnetNodePurchased = "botnet-node.purchased";
    public const string ActivityStarted = "activity.started";
    public const string CrimeAttemptResolved = "crime.attempt-resolved";

    private static readonly HashSet<string> known = new(StringComparer.Ordinal)
    {
        HackCompleted,
        ServerDiscovered,
        ServerAnalyzed,
        ServerConnected,
        RootAccessGained,
        BackdoorInstalled,
        CloudServerPurchased,
        FileRead,
        FileCreated,
        BotnetNodePurchased,
        ActivityStarted,
        CrimeAttemptResolved
    };

    public static bool IsKnown(string? id) => !string.IsNullOrWhiteSpace(id) && known.Contains(id);
}
