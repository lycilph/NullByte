using System.Text.Json.Nodes;

namespace NullByte.Core.Persistence.Migrations;

/// <summary>
/// Adds ports to the servers of existing saves. The shipped servers get the ports they have in the game's data,
/// frozen here so that the migration never depends on a data file that can change. Servers that are already
/// rooted keep their root access, and their ports count as open. Any other server (a cloud server, say) has none.
/// </summary>
public sealed class V12ToV13Migration : ISaveMigration
{
    private static readonly Dictionary<string, (string[] Ports, int Required)> ShippedPorts = new(StringComparer.Ordinal)
    {
        ["sigma-cosmetics"] = (new[] { "ssh" }, 1),
        ["joesguns"] = (new[] { "ssh", "http" }, 1),
        ["harbor"] = (new[] { "ssh", "ftp" }, 2),
        ["catalyst"] = (new[] { "ftp", "smtp", "http" }, 2),
        ["datavault"] = (new[] { "ssh", "smtp", "sql" }, 2),
        ["phantom"] = (new[] { "ssh", "ftp", "smtp" }, 3),
        ["neurocore"] = (new[] { "ftp", "smtp", "http", "sql" }, 3),
        ["blackice"] = (new[] { "ssh", "ftp", "http", "sql" }, 4),
        ["null"] = (new[] { "ssh", "ftp", "smtp", "http", "sql" }, 5)
    };

    public int FromVersion => 12;

    private static JsonArray ToArray(IEnumerable<string> values)
    {
        var array = new JsonArray();
        foreach (var value in values)
            array.Add(value);
        return array;
    }

    public void Migrate(JsonObject save)
    {
        ArgumentNullException.ThrowIfNull(save);

        var servers = save["servers"] as JsonArray
            ?? throw new InvalidDataException("The version 12 save has no servers.");

        foreach (var node in servers)
        {
            if (node is not JsonObject server)
                throw new InvalidDataException("A server in the version 12 save is not an object.");

            var hostname = server["hostname"]?.GetValue<string>();
            var isCloud = server["isCloudServer"] is JsonValue cloud && cloud.TryGetValue<bool>(out var c) && c;
            var isRooted = server["hasRootAccess"] is JsonValue rooted && rooted.TryGetValue<bool>(out var r) && r;

            var ports = Array.Empty<string>();
            var required = 0;

            if (!isCloud && hostname is not null && ShippedPorts.TryGetValue(hostname, out var shipped))
                (ports, required) = shipped;

            var open = isRooted ? ports : Array.Empty<string>();

            server["ports"] = ToArray(ports);
            server["requiredPorts"] = required;
            server["openPorts"] = ToArray(open);
        }
    }
}
