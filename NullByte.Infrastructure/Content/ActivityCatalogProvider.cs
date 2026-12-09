using System.Collections.Immutable;
using System.Text.Json;
using NullByte.Content;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Maps the authored activity catalogue into immutable Core definition DTOs.</summary>
public sealed class ActivityCatalogProvider : IActivityCatalogProvider
{
    public ActivityCatalogDefinition Load()
    {
        var assembly = typeof(ContentAssemblyMarker).Assembly;
        var name = assembly.GetManifestResourceNames().SingleOrDefault(x => x.EndsWith(".Activities.activities.json", StringComparison.Ordinal));
        if (name is null) throw new InvalidDataException("The authored activity catalogue is missing.");
        using var stream = assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("The authored activity catalogue cannot be opened.");
        using var document = JsonDocument.Parse(stream);
        var root = document.RootElement;
        var courses = root.GetProperty("courses").EnumerateArray().Select(x => new ActivityCourseDefinition(
            Text(x, "name"), FacilityKind(x.GetProperty("kind").GetString()!), x.GetProperty("costPerSecond").GetDecimal(), Doubles(x.GetProperty("experiencePerSecond")))).ToImmutableArray();
        var facilities = root.GetProperty("facilities").EnumerateArray().Select(x => new ActivityFacilityDefinition(
            Text(x, "name"), FacilityKind(x.GetProperty("kind").GetString()!), Number(x, "experienceMultiplier"), x.GetProperty("costMultiplier").GetDecimal())).ToImmutableArray();
        var companies = root.GetProperty("companies").EnumerateArray().Select(company => new ActivityCompanyDefinition(
            Text(company, "name"), company.GetProperty("careers").EnumerateArray().Select(career => new ActivityCareerDefinition(
                Text(career, "name"), career.GetProperty("ranks").EnumerateArray().Select(rank => new ActivityRankDefinition(
                    Text(rank, "title"), Number(rank, "salaryPerSecond"), Number(rank, "reputationPerSecond"), Number(rank, "requiredReputation"),
                    Integers(rank.GetProperty("requiredLevels")), Doubles(rank.GetProperty("experiencePerSecond")), Doubles(rank.GetProperty("reputationWeights")),
                    rank.TryGetProperty("reputationSkillFloor", out var floor) ? ReadNonNegative(floor, "reputationSkillFloor") : 0)).ToImmutableArray())).ToImmutableArray())).ToImmutableArray();
        var crimes = root.GetProperty("crimes").EnumerateArray().Select(x => new ActivityCrimeDefinition(
            Text(x, "name"), Number(x, "durationSeconds"), x.GetProperty("money").GetDecimal(), Number(x, "difficulty"), Doubles(x.GetProperty("experience")), Doubles(x.GetProperty("successWeights")))).ToImmutableArray();
        Validate(courses, facilities, companies, crimes);
        return new ActivityCatalogDefinition(courses, facilities, companies, crimes);
    }

    private static string Text(JsonElement element, string name)
    {
        var value = element.GetProperty(name).GetString();
        if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException($"Activity member '{name}' is empty.");
        return value;
    }

    private static double Number(JsonElement element, string name) =>
        ReadNonNegative(element.GetProperty(name), name);

    private static double ReadNonNegative(JsonElement element, string name)
    {
        var value = element.GetDouble();
        if (!double.IsFinite(value) || value < 0)
            throw new InvalidDataException($"Activity member '{name}' must be finite and non-negative.");
        return value;
    }
    private static string FacilityKind(string value) => value.ToLowerInvariant() switch { "university" => "Study", "gym" => "Training", _ => throw new InvalidDataException($"Unknown activity facility kind '{value}'.") };
    private static ImmutableDictionary<string, double> Doubles(JsonElement element)
    {
        var builder = ImmutableDictionary.CreateBuilder<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in element.EnumerateObject()) { var value = property.Value.GetDouble(); if (!double.IsFinite(value) || value < 0) throw new InvalidDataException($"Invalid activity value '{property.Name}'."); builder.Add(property.Name, value); }
        return builder.ToImmutable();
    }
    private static ImmutableDictionary<string, int> Integers(JsonElement element)
    {
        var builder = ImmutableDictionary.CreateBuilder<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in element.EnumerateObject()) { var value = property.Value.GetInt32(); if (value < 0) throw new InvalidDataException($"Invalid activity requirement '{property.Name}'."); builder.Add(property.Name, value); }
        return builder.ToImmutable();
    }
    private static void Validate(ImmutableArray<ActivityCourseDefinition> courses, ImmutableArray<ActivityFacilityDefinition> facilities, ImmutableArray<ActivityCompanyDefinition> companies, ImmutableArray<ActivityCrimeDefinition> crimes)
    {
        if (courses.IsEmpty || facilities.IsEmpty || companies.IsEmpty || crimes.IsEmpty)
            throw new InvalidDataException("Activity catalogue sections must not be empty.");

        if (HasDuplicateIds(courses.Select(x => x.Id)) || HasDuplicateIds(facilities.Select(x => x.Id)) ||
            HasDuplicateIds(companies.Select(x => x.Id)) || HasDuplicateIds(crimes.Select(x => x.Id)))
            throw new InvalidDataException("Activity definition names must be unique within each section.");

        if (courses.Any(course => course.CostPerSecond < 0 || !facilities.Any(facility => facility.Kind == course.Kind)))
            throw new InvalidDataException("Activity courses must have non-negative costs and a matching facility.");
        if (facilities.Any(facility => facility.ExperienceMultiplier <= 0 || facility.CostMultiplier <= 0))
            throw new InvalidDataException("Activity facility multipliers must be positive.");
        if (companies.Any(company => company.Careers.IsEmpty || HasDuplicateIds(company.Careers.Select(career => career.Id)) ||
            company.Careers.Any(career => career.Ranks.IsEmpty || career.Ranks.Any(rank =>
                rank.ReputationWeights.IsEmpty || rank.ReputationWeights.Values.Sum() <= 0))))
            throw new InvalidDataException("Companies must define career ranks with positive reputation weights.");
        if (crimes.Any(crime => crime.DurationSeconds <= 0 || crime.Difficulty <= 0 ||
            crime.SuccessWeights.IsEmpty || crime.SuccessWeights.Values.Sum() <= 0))
            throw new InvalidDataException("Crimes must define positive duration, difficulty and success weights.");
    }

    private static bool HasDuplicateIds(IEnumerable<string> ids) =>
        ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ids.Count();
}
