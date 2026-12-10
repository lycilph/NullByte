using System.Collections.Immutable;
using System.Text.Json;
using NullByte.Content.Activities;
using NullByte.Core.Gameplay;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads authored activity content and maps it to Core-owned immutable definition DTOs.</summary>
public sealed class ActivityCatalogProvider : IActivityCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly string manifestPath;

    public ActivityCatalogProvider()
        : this(Path.Combine(AppContext.BaseDirectory, "Content", "manifest.json"))
    {
    }

    public ActivityCatalogProvider(string manifestPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(manifestPath);
        this.manifestPath = Path.GetFullPath(manifestPath);
    }

    public ActivityCatalogDefinition Load()
    {
        var contentPath = ResolveContentPath();
        var json = File.ReadAllText(contentPath);
        var definition = JsonSerializer.Deserialize<ActivityCatalogContentDefinition>(json, JsonOptions)
            ?? throw new InvalidDataException("The activity content is empty.");

        var errors = new ActivityCatalogContentValidator().Validate(definition);
        if (errors.Count > 0)
        {
            var details = string.Join(
                Environment.NewLine,
                errors.Select(error => $"{error.Path}: {error.Message}"));
            throw new InvalidDataException($"The activity content is invalid:{Environment.NewLine}{details}");
        }

        return new ActivityCatalogDefinition(
            definition.Courses.Select(course => new ActivityCourseDefinition(
                course.Name,
                MapKind(course.Kind),
                course.CostPerSecond,
                ToImmutable(course.ExperiencePerSecond),
                course.AllowedFacilityIds.ToImmutableArray())).ToImmutableArray(),
            definition.Facilities.Select(facility => new ActivityFacilityDefinition(
                facility.Name,
                MapKind(facility.Kind),
                facility.ExperienceMultiplier,
                facility.CostMultiplier)).ToImmutableArray(),
            definition.Companies.Select(company => new ActivityCompanyDefinition(
                company.Name,
                company.Careers.Select(career => new ActivityCareerDefinition(
                    career.Name,
                    career.Ranks.Select(rank => new ActivityRankDefinition(
                        rank.Title,
                        rank.SalaryPerSecond,
                        rank.ReputationPerSecond,
                        rank.RequiredReputation,
                        ToImmutable(rank.RequiredLevels),
                        ToImmutable(rank.ExperiencePerSecond),
                        ToImmutable(rank.ReputationWeights),
                        rank.ReputationSkillFloor)).ToImmutableArray())).ToImmutableArray())).ToImmutableArray(),
            definition.Crimes.Select(crime => new ActivityCrimeDefinition(
                crime.Name,
                crime.DurationSeconds,
                crime.Money,
                crime.Difficulty,
                ToImmutable(crime.Experience),
                ToImmutable(crime.SuccessWeights))).ToImmutableArray());
    }

    private string ResolveContentPath()
    {
        using var stream = File.OpenRead(manifestPath);
        using var document = JsonDocument.Parse(stream);

        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("activities", out var activitiesProperty) ||
            activitiesProperty.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(activitiesProperty.GetString()))
        {
            throw new InvalidDataException(
                $"The content manifest '{manifestPath}' must declare a non-empty 'activities' file.");
        }

        var relativePath = activitiesProperty.GetString()!;
        if (Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException("The 'activities' manifest entry must be a relative path.");
        }

        var contentDirectory = Path.GetDirectoryName(manifestPath)!;
        var contentPath = Path.GetFullPath(Path.Combine(contentDirectory, relativePath));
        var directoryPrefix = Path.GetFullPath(contentDirectory) + Path.DirectorySeparatorChar;
        if (!contentPath.StartsWith(directoryPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException("The 'activities' manifest entry must resolve within the content directory.");
        }

        return contentPath;
    }

    private static string MapKind(string kind) => kind.ToLowerInvariant() switch
    {
        "university" => "Study",
        "gym" => "Training",
        _ => throw new InvalidDataException($"Unknown activity facility kind '{kind}'.")
    };

    private static ImmutableDictionary<string, double> ToImmutable(IReadOnlyDictionary<string, double> values) =>
        ImmutableDictionary.CreateRange(StringComparer.OrdinalIgnoreCase, values);

    private static ImmutableDictionary<string, int> ToImmutable(IReadOnlyDictionary<string, int> values) =>
        ImmutableDictionary.CreateRange(StringComparer.OrdinalIgnoreCase, values);
}
