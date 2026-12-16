using NullByte.Content.Activities;

namespace NullByte.Content.Tests;

public sealed class ActivityCatalogContentValidatorTests
{
    private readonly ActivityCatalogContentValidator _validator = new();

    [Fact]
    public void Validate_EmptyCatalog_ReturnsSectionRequiredCode()
    {
        var errors = _validator.Validate(new ActivityCatalogContentDefinition());

        Assert.Contains(errors, error => error.Code == "activities.section.required");
    }

    [Fact]
    public void Validate_FacilityWithEmptyName_ReturnsNameRequiredCode()
    {
        var catalog = new ActivityCatalogContentDefinition { Facilities = [CreateFacility(name: "")] };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.name.required" && error.Path == "facilities[0].name");
    }

    [Fact]
    public void Validate_DuplicateFacilityNames_ReturnsNameDuplicateCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility("rothman-university"), CreateFacility("ROTHMAN-UNIVERSITY")]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.name.duplicate" && error.Path == "facilities[1].name");
    }

    [Fact]
    public void Validate_FacilityWithUnknownKind_ReturnsKindUnknownCode()
    {
        var catalog = new ActivityCatalogContentDefinition { Facilities = [CreateFacility(kind: "school")] };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.kind.unknown" && error.Path == "facilities[0].kind");
    }

    [Fact]
    public void Validate_CourseKindWithoutFacility_ReturnsFacilityUnknownCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility(kind: "gym")],
            Courses = [CreateCourse()]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.facility.unknown" && error.Path == "courses[0].kind");
    }

    [Fact]
    public void Validate_CompanyWithoutCareers_ReturnsCareersRequiredCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Companies = [new ActivityCompanyDefinition { Name = "pixelworks" }]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.careers.required" && error.Path == "companies[0].careers");
    }

    [Fact]
    public void Validate_CareerWithoutRanks_ReturnsRanksRequiredCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Companies =
            [
                new ActivityCompanyDefinition
                {
                    Name = "pixelworks",
                    Careers = [new ActivityCareerDefinition { Name = "software" }]
                }
            ]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.ranks.required" && error.Path == "companies[0].careers[0].ranks");
    }

    [Fact]
    public void Validate_CourseWithUnknownSkill_ReturnsSkillUnknownCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility()],
            Courses = [CreateCourse(experiencePerSecond: new Dictionary<string, double> { ["bogus"] = 1 })]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.skill.unknown" && error.Path == "courses[0].experiencePerSecond.bogus");
    }

    [Fact]
    public void Validate_CourseWithoutSkillValues_ReturnsSkillsRequiredCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility()],
            Courses = [CreateCourse(experiencePerSecond: new Dictionary<string, double>())]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.skills.required" && error.Path == "courses[0].experiencePerSecond");
    }

    [Fact]
    public void Validate_CrimeWithZeroSuccessWeights_ReturnsWeightsPositiveCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Crimes =
            [
                new ActivityCrimeDefinition
                {
                    Name = "shoplift",
                    DurationSeconds = 10,
                    Money = 100m,
                    Difficulty = 0.5,
                    Experience = new Dictionary<string, double> { ["hacking"] = 1 },
                    SuccessWeights = new Dictionary<string, double> { ["hacking"] = 0 }
                }
            ]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "activity.weights.positive" && error.Path == "crimes[0].successWeights");
    }

    [Fact]
    public void Validate_FacilityWithZeroExperienceMultiplier_ReturnsValuePositiveCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility() with { ExperienceMultiplier = 0 }]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "value.positive" && error.Path == "facilities[0].experienceMultiplier");
    }

    [Fact]
    public void Validate_CourseWithNegativeCost_ReturnsValueNonNegativeCode()
    {
        var catalog = new ActivityCatalogContentDefinition
        {
            Facilities = [CreateFacility()],
            Courses = [CreateCourse() with { CostPerSecond = -1m }]
        };

        var errors = _validator.Validate(catalog);

        Assert.Contains(errors, error =>
            error.Code == "value.nonNegative" && error.Path == "courses[0].costPerSecond");
    }

    private static ActivityFacilityDefinition CreateFacility(
        string name = "rothman-university",
        string kind = "university") =>
        new()
        {
            Name = name,
            Kind = kind,
            ExperienceMultiplier = 1,
            CostMultiplier = 1m
        };

    private static ActivityCourseDefinition CreateCourse(
        IReadOnlyDictionary<string, double>? experiencePerSecond = null) =>
        new()
        {
            Name = "algorithms",
            Kind = "university",
            CostPerSecond = 0m,
            ExperiencePerSecond = experiencePerSecond ??
                new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["hacking"] = 1 }
        };
}
