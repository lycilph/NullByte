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

    private static readonly IReadOnlySet<string> known = new HashSet<string>(StringComparer.Ordinal)
    {
        HackCompleted,
        ServerDiscovered,
        ServerAnalyzed,
        ServerConnected,
        RootAccessGained,
        BackdoorInstalled,
        CloudServerPurchased,
        FileRead
    };

    public static IReadOnlySet<string> Known => known;

    public static bool IsKnown(string? id) => !string.IsNullOrWhiteSpace(id) && known.Contains(id);
}
