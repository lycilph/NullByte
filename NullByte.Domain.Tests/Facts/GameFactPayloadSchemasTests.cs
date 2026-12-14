using NullByte.Domain.Activities;
using NullByte.Domain.Facts;
using System.Text.Json;

namespace NullByte.Domain.Tests.Facts;

public sealed class GameFactPayloadSchemasTests
{
    [Fact]
    public void GetFields_FactPayloads_DeclaresEverySerializedFieldWithItsJsonType()
    {
        var serverId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        IGameFact[] facts =
        [
            new StatusInspectedFact(),
            new HackCompletedFact("n00dles", true, 12.5m, 1.2),
            new ServersDiscoveredFact([new DiscoveredServer(serverId, "n00dles")]),
            new ServerAnalyzedFact(serverId, "n00dles"),
            new ServerConnectedFact(serverId, "n00dles", "home"),
            new RootAccessGainedFact(serverId, "n00dles"),
            new BackdoorInstalledFact(serverId, "n00dles"),
            new CloudServerPurchasedFact(serverId, "cloud-1", 16, 100m),
            new FileReadFact(serverId, "n00dles", "etc/profile.txt", "profile.txt"),
            new FileCreatedFact(serverId, "n00dles", "home/readme.txt", "readme.txt"),
            new BotnetNodePurchasedFact(2, 500m),
            new ActivityStartedFact(ActivityKind.Study, "computer-science", "rothman-university", null, null),
            new CrimeAttemptResolvedFact("shoplift", false, 0m),
            new ScriptStartedFact(42, "home", "worker.cs", 4, 2.5)
        ];
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

        foreach (var fact in facts)
        {
            var payload = JsonSerializer.SerializeToElement(fact, fact.GetType(), options);
            var fields = GameFactPayloadSchemas.GetFields(fact.Id);

            if (fact is StatusInspectedFact)
            {
                Assert.Empty(fields);
                continue;
            }

            Assert.NotEmpty(fields);
            foreach (var (field, type) in fields)
            {
                Assert.True(payload.TryGetProperty(field, out var value), $"{fact.Id} is missing serialized field '{field}'.");
                Assert.Equal(ExpectedJsonKind(type, value), value.ValueKind);
            }
        }
    }

    private static JsonValueKind ExpectedJsonKind(string type, JsonElement value) =>
        type switch
        {
            "string" or "guid" => JsonValueKind.String,
            "nullableString" => value.ValueKind is JsonValueKind.String or JsonValueKind.Null
                ? value.ValueKind
                : JsonValueKind.Undefined,
            "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? value.ValueKind
                : JsonValueKind.Undefined,
            "integer" or "decimal" or "number" => JsonValueKind.Number,
            "array" or "stringArray" => JsonValueKind.Array,
            _ => JsonValueKind.Undefined
        };
}
