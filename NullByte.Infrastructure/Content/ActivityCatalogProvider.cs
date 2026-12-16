using NullByte.Content.Activities;
using NullByte.Core.Gameplay.Catalogs;
using System.Collections.Immutable;
using System.Text.Json;

namespace NullByte.Infrastructure.Content;

/// <summary>Loads authored activity content and maps it to Core-owned immutable definition DTOs.</summary>
public sealed class ActivityCatalogProvider : IActivityCatalogProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ContentManifestProvider manifestProvider;

    public ActivityCatalogProvider()
        : this(new ContentManifestProvider())
    {
    }

    public ActivityCatalogProvider(string manifestPath)
        : this(new ContentManifestProvider(manifestPath))
    {
    }

    public ActivityCatalogProvider(ContentManifestProvider manifestProvider)
    {
        ArgumentNullException.ThrowIfNull(manifestProvider);
        this.manifestProvider = manifestProvider;
    }

    public ActivityCatalogDefinition Load()
    {
        var contentPath = manifestProvider.GetContentFilePath("activities");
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
            definition.Courses.Select(course => new NullByte.Core.Gameplay.Catalogs.ActivityCourseDefinition(
                course.Name,
                MapKind(course.Kind),
                course.CostPerSecond,
                ToImmutable(course.ExperiencePerSecond),
                course.AllowedFacilityIds.ToImmutableArray())).ToImmutableArray(),
            definition.Facilities.Select(facility => new NullByte.Core.Gameplay.Catalogs.ActivityFacilityDefinition(
                facility.Name,
                MapKind(facility.Kind),
                facility.ExperienceMultiplier,
                facility.CostMultiplier)).ToImmutableArray(),
            definition.Companies.Select(company => new NullByte.Core.Gameplay.Catalogs.ActivityCompanyDefinition(
                company.Name,
                company.Careers.Select(career => new NullByte.Core.Gameplay.Catalogs.ActivityCareerDefinition(
                    career.Name,
                    career.Ranks.Select(rank => new NullByte.Core.Gameplay.Catalogs.ActivityRankDefinition(
                        rank.Title,
                        rank.SalaryPerSecond,
                        rank.ReputationPerSecond,
                        rank.RequiredReputation,
                        ToImmutable(rank.RequiredLevels),
                        ToImmutable(rank.ExperiencePerSecond),
                        ToImmutable(rank.ReputationWeights),
                        rank.ReputationSkillFloor)).ToImmutableArray())).ToImmutableArray())).ToImmutableArray(),
            definition.Crimes.Select(crime => new NullByte.Core.Gameplay.Catalogs.ActivityCrimeDefinition(
                crime.Name,
                crime.DurationSeconds,
                crime.Money,
                crime.Difficulty,
                ToImmutable(crime.Experience),
                ToImmutable(crime.SuccessWeights))).ToImmutableArray());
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
