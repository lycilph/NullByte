using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Factions;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NullByte.Presentation.Persistence;

internal sealed class ActivityTargetJsonConverter : JsonConverter<ActivityTarget>
{
    public override ActivityTarget Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartObject)
            throw new JsonException("Activity targets must be JSON objects.");

        using var document = JsonDocument.ParseValue(ref reader);
        var properties = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (!properties.TryAdd(property.Name, property.Value))
                throw new JsonException($"Duplicate activity target property '{property.Name}'.");
        }

        var kind = ReadString(properties, "kind");
        return kind.ToLowerInvariant() switch
        {
            "study" => ReadCourse(properties, kind, static (courseId, facilityId) => new ActivityTarget.Study(courseId, facilityId)),
            "training" => ReadCourse(properties, kind, static (courseId, facilityId) => new ActivityTarget.Training(courseId, facilityId)),
            "factionwork" => ReadFactionWork(properties, kind),
            "companywork" => ReadCompanyWork(properties, kind),
            "crime" => ReadCrime(properties, kind),
            _ => throw new JsonException($"Unknown activity target kind '{kind}'.")
        };
    }

    public override void Write(Utf8JsonWriter writer, ActivityTarget value, JsonSerializerOptions options)
    {
        ArgumentNullException.ThrowIfNull(writer);
        if (value is null)
            throw new JsonException("Cannot serialize a null activity target.");

        writer.WriteStartObject();
        switch (value)
        {
            case ActivityTarget.Study study:
                writer.WriteString("kind", "study");
                writer.WriteString("courseId", study.CourseId);
                writer.WriteString("facilityId", study.FacilityId);
                break;
            case ActivityTarget.Training training:
                writer.WriteString("kind", "training");
                writer.WriteString("courseId", training.CourseId);
                writer.WriteString("facilityId", training.FacilityId);
                break;
            case ActivityTarget.FactionWork faction:
                writer.WriteString("kind", "factionWork");
                writer.WriteString("factionId", faction.FactionId);
                writer.WriteString("workKind", WorkKindName(faction.WorkKind));
                break;
            case ActivityTarget.CompanyWork company:
                writer.WriteString("kind", "companyWork");
                writer.WriteString("companyId", company.CompanyId);
                writer.WriteString("careerId", company.CareerId);
                writer.WriteString("rankId", company.RankId);
                break;
            case ActivityTarget.Crime crime:
                writer.WriteString("kind", "crime");
                writer.WriteString("crimeId", crime.CrimeId);
                break;
            default:
                throw new JsonException("Unsupported activity target.");
        }
        writer.WriteEndObject();
    }

    private static ActivityTarget ReadCourse(
        Dictionary<string, JsonElement> properties,
        string kind,
        Func<string, string, ActivityTarget> factory)
    {
        EnsureProperties(properties, kind, "courseId", "facilityId");
        return factory(
            ReadString(properties, "courseId"),
            ReadString(properties, "facilityId"));
    }

    private static ActivityTarget ReadFactionWork(Dictionary<string, JsonElement> properties, string kind)
    {
        EnsureProperties(properties, kind, "factionId", "workKind");
        return new ActivityTarget.FactionWork(
            ReadString(properties, "factionId"),
            ParseWorkKind(ReadString(properties, "workKind")));
    }

    private static ActivityTarget ReadCompanyWork(Dictionary<string, JsonElement> properties, string kind)
    {
        EnsureProperties(properties, kind, "companyId", "careerId", "rankId");
        return new ActivityTarget.CompanyWork(
            ReadString(properties, "companyId"),
            ReadString(properties, "careerId"),
            ReadString(properties, "rankId"));
    }

    private static ActivityTarget ReadCrime(Dictionary<string, JsonElement> properties, string kind)
    {
        EnsureProperties(properties, kind, "crimeId");
        return new ActivityTarget.Crime(ReadString(properties, "crimeId"));
    }

    private static void EnsureProperties(
        Dictionary<string, JsonElement> properties,
        string kind,
        params string[] required)
    {
        var expected = new HashSet<string>(required, StringComparer.OrdinalIgnoreCase) { "kind" };
        if (properties.Count != expected.Count || properties.Keys.Any(key => !expected.Contains(key)))
            throw new JsonException($"Activity target '{kind}' has unexpected or missing properties.");
    }

    private static string ReadString(Dictionary<string, JsonElement> properties, string name)
    {
        if (!properties.TryGetValue(name, out var element))
            throw new JsonException($"Activity target is missing '{name}'.");
        if (element.ValueKind != JsonValueKind.String)
            throw new JsonException($"Activity target property '{name}' must be a string.");
        return element.GetString() ?? throw new JsonException($"Activity target property '{name}' cannot be null.");
    }

    private static FactionWorkKind ParseWorkKind(string value) => value.ToLowerInvariant() switch
    {
        "hacking" => FactionWorkKind.Hacking,
        "field" => FactionWorkKind.Field,
        "security" => FactionWorkKind.Security,
        _ => throw new JsonException($"Unknown faction work kind '{value}'.")
    };

    private static string WorkKindName(FactionWorkKind kind) => kind switch
    {
        FactionWorkKind.Hacking => "hacking",
        FactionWorkKind.Field => "field",
        FactionWorkKind.Security => "security",
        _ => throw new JsonException("Unsupported faction work kind.")
    };
}
