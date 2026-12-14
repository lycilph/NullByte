using System.Collections.Immutable;

namespace NullByte.Domain.Facts;

/// <summary>Declares the public payload fields and JSON value types for each authored fact ID.</summary>
public static class GameFactPayloadSchemas
{
    private static readonly ImmutableDictionary<string, ImmutableDictionary<string, string>> schemas =
        new Dictionary<string, ImmutableDictionary<string, string>>(StringComparer.Ordinal)
        {
            [GameFactIds.StatusInspected] = Fields(),
            [GameFactIds.HackCompleted] = Fields(
                ("hostname", "string"), ("targetHostname", "string"), ("succeeded", "boolean"),
                ("moneyTransferred", "decimal"), ("securityAfter", "number")),
            [GameFactIds.ServersDiscovered] = Fields(("servers", "array"), ("hostnames", "stringArray")),
            [GameFactIds.ServerAnalyzed] = Fields(("serverId", "guid"), ("hostname", "string")),
            [GameFactIds.ServerConnected] = Fields(("serverId", "guid"), ("hostname", "string"), ("previousHostname", "nullableString")),
            [GameFactIds.RootAccessGained] = Fields(("serverId", "guid"), ("hostname", "string")),
            [GameFactIds.BackdoorInstalled] = Fields(("serverId", "guid"), ("hostname", "string")),
            [GameFactIds.CloudServerPurchased] = Fields(("serverId", "guid"), ("hostname", "string"), ("ramGb", "number"), ("cost", "decimal")),
            [GameFactIds.FileRead] = Fields(("serverId", "guid"), ("hostname", "string"), ("path", "string"), ("filename", "string")),
            [GameFactIds.FileCreated] = Fields(("serverId", "guid"), ("hostname", "string"), ("path", "string"), ("filename", "string")),
            [GameFactIds.BotnetNodePurchased] = Fields(("nodeIndex", "integer"), ("node", "integer"), ("cost", "decimal")),
            [GameFactIds.ActivityStarted] = Fields(
                ("kind", "integer"), ("kindName", "string"), ("definitionId", "string"), ("course", "string"),
                ("facilityId", "nullableString"), ("companyId", "nullableString"), ("company", "nullableString"),
                ("careerId", "nullableString"), ("career", "nullableString")),
            [GameFactIds.CrimeAttemptResolved] = Fields(("crimeId", "string"), ("succeeded", "boolean"), ("reward", "decimal")),
            [GameFactIds.ScriptStarted] = Fields(
                ("processId", "integer"), ("hostname", "string"), ("filename", "string"),
                ("threads", "integer"), ("ramCost", "number"))
        }.ToImmutableDictionary(StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, string> GetFields(string factId) =>
        schemas.TryGetValue(factId, out var fields)
            ? fields
            : ImmutableDictionary<string, string>.Empty;

    private static ImmutableDictionary<string, string> Fields(params (string Name, string Type)[] fields) =>
        fields.ToImmutableDictionary(field => field.Name, field => field.Type, StringComparer.Ordinal);
}
