namespace NullByte.Content.Activities;

/// <summary>Validates authored activity content before it crosses into Core.</summary>
public sealed class ActivityCatalogContentValidator
{
    private static readonly HashSet<string> FacilityKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "university", "gym"
    };

    private static readonly HashSet<string> SkillNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "hacking", "strength", "defense", "dexterity", "agility", "charisma"
    };

    public IReadOnlyList<ActivityContentValidationError> Validate(ActivityCatalogContentDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        List<ActivityContentValidationError> errors = [];

        ValidateSection(definition.Courses, "courses");
        ValidateSection(definition.Facilities, "facilities");
        ValidateSection(definition.Companies, "companies");
        ValidateSection(definition.Crimes, "crimes");

        ValidateUnique(definition.Courses, x => x.Name, "courses");
        ValidateUnique(definition.Facilities, x => x.Name, "facilities");
        ValidateUnique(definition.Companies, x => x.Name, "companies");
        ValidateUnique(definition.Crimes, x => x.Name, "crimes");

        for (var i = 0; i < definition.Facilities.Count; i++)
        {
            var facility = definition.Facilities[i];
            var path = $"facilities[{i}]";
            ValidateName(facility.Name, $"{path}.name");
            ValidateKind(facility.Kind, $"{path}.kind");
            ValidatePositive(facility.ExperienceMultiplier, $"{path}.experienceMultiplier");
            if (facility.CostMultiplier <= 0)
                Add("value.positive", $"{path}.costMultiplier", "Cost multiplier must be positive.");
        }

        for (var i = 0; i < definition.Courses.Count; i++)
        {
            var course = definition.Courses[i];
            var path = $"courses[{i}]";
            ValidateName(course.Name, $"{path}.name");
            ValidateKind(course.Kind, $"{path}.kind");
            if (course.CostPerSecond < 0)
                Add("value.nonNegative", $"{path}.costPerSecond", "Cost must be non-negative.");
            if (!definition.Facilities.Any(x => string.Equals(x.Kind, course.Kind, StringComparison.OrdinalIgnoreCase)))
                Add("activity.facility.unknown", $"{path}.kind", $"No facility is defined for kind '{course.Kind}'.");
            ValidateSkills(course.ExperiencePerSecond, $"{path}.experiencePerSecond", requireEntries: true);
            ValidateUnique(course.AllowedFacilityIds, x => x, $"{path}.allowedFacilityIds");
            foreach (var facilityId in course.AllowedFacilityIds)
            {
                var facility = definition.Facilities.FirstOrDefault(x => string.Equals(x.Name, facilityId, StringComparison.OrdinalIgnoreCase));
                if (facility is null || !string.Equals(facility.Kind, course.Kind, StringComparison.OrdinalIgnoreCase))
                    Add("activity.facility.unknown", $"{path}.allowedFacilityIds", $"Facility '{facilityId}' does not exist or is incompatible with course kind '{course.Kind}'.");
            }
        }

        for (var companyIndex = 0; companyIndex < definition.Companies.Count; companyIndex++)
        {
            var company = definition.Companies[companyIndex];
            var companyPath = $"companies[{companyIndex}]";
            ValidateName(company.Name, $"{companyPath}.name");
            if (company.Careers.Count == 0)
                Add("activity.careers.required", $"{companyPath}.careers", "At least one career is required.");
            ValidateUnique(company.Careers, x => x.Name, $"{companyPath}.careers");

            for (var careerIndex = 0; careerIndex < company.Careers.Count; careerIndex++)
            {
                var career = company.Careers[careerIndex];
                var careerPath = $"{companyPath}.careers[{careerIndex}]";
                ValidateName(career.Name, $"{careerPath}.name");
                if (career.Ranks.Count == 0)
                    Add("activity.ranks.required", $"{careerPath}.ranks", "At least one rank is required.");

                for (var rankIndex = 0; rankIndex < career.Ranks.Count; rankIndex++)
                {
                    var rank = career.Ranks[rankIndex];
                    var rankPath = $"{careerPath}.ranks[{rankIndex}]";
                    ValidateName(rank.Title, $"{rankPath}.title");
                    ValidateNonNegative(rank.SalaryPerSecond, $"{rankPath}.salaryPerSecond");
                    ValidateNonNegative(rank.ReputationPerSecond, $"{rankPath}.reputationPerSecond");
                    ValidateNonNegative(rank.RequiredReputation, $"{rankPath}.requiredReputation");
                    ValidateNonNegative(rank.ReputationSkillFloor, $"{rankPath}.reputationSkillFloor");
                    ValidateLevels(rank.RequiredLevels, $"{rankPath}.requiredLevels");
                    ValidateSkills(rank.ExperiencePerSecond, $"{rankPath}.experiencePerSecond", requireEntries: true);
                    ValidateSkills(rank.ReputationWeights, $"{rankPath}.reputationWeights", requireEntries: true);
                    if (rank.ReputationWeights.Values.Sum() <= 0)
                        Add("activity.weights.positive", $"{rankPath}.reputationWeights", "At least one reputation weight must be positive.");
                }
            }
        }

        for (var i = 0; i < definition.Crimes.Count; i++)
        {
            var crime = definition.Crimes[i];
            var path = $"crimes[{i}]";
            ValidateName(crime.Name, $"{path}.name");
            ValidatePositive(crime.DurationSeconds, $"{path}.durationSeconds");
            ValidateNonNegativeMoney(crime.Money, $"{path}.money");
            ValidatePositive(crime.Difficulty, $"{path}.difficulty");
            ValidateSkills(crime.Experience, $"{path}.experience", requireEntries: true);
            ValidateSkills(crime.SuccessWeights, $"{path}.successWeights", requireEntries: true);
            if (crime.SuccessWeights.Values.Sum() <= 0)
                Add("activity.weights.positive", $"{path}.successWeights", "At least one success weight must be positive.");
        }

        return errors;

        void ValidateSection<T>(IReadOnlyCollection<T> items, string path)
        {
            if (items.Count == 0)
                Add("activities.section.required", path, "Section must not be empty.");
        }

        void ValidateUnique<T>(IReadOnlyCollection<T> items, Func<T, string> getName, string path)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < items.Count; i++)
            {
                var name = getName(items.ElementAt(i));
                if (!string.IsNullOrWhiteSpace(name) && !seen.Add(name.Trim()))
                    Add("activity.name.duplicate", $"{path}[{i}].name", $"Name '{name}' is not unique.");
            }
        }

        void ValidateName(string value, string path)
        {
            if (string.IsNullOrWhiteSpace(value))
                Add("activity.name.required", path, "Name is required.");
        }

        void ValidateKind(string value, string path)
        {
            if (!FacilityKinds.Contains(value))
                Add("activity.kind.unknown", path, $"Unknown facility kind '{value}'. Expected university or gym.");
        }

        void ValidatePositive(double value, string path)
        {
            if (!double.IsFinite(value) || value <= 0)
                Add("value.positive", path, "Value must be finite and positive.");
        }

        void ValidateNonNegative(double value, string path)
        {
            if (!double.IsFinite(value) || value < 0)
                Add("value.nonNegative", path, "Value must be finite and non-negative.");
        }

        void ValidateNonNegativeMoney(decimal value, string path)
        {
            if (value < 0)
                Add("value.nonNegative", path, "Value must be non-negative.");
        }

        void ValidateLevels(IReadOnlyDictionary<string, int> values, string path)
        {
            foreach (var (skill, level) in values)
            {
                if (!SkillNames.Contains(skill))
                    Add("activity.skill.unknown", $"{path}.{skill}", $"Unknown skill '{skill}'.");
                if (level < 0)
                    Add("value.nonNegative", $"{path}.{skill}", "Required level must be non-negative.");
            }
        }

        void ValidateSkills(IReadOnlyDictionary<string, double> values, string path, bool requireEntries)
        {
            if (requireEntries && values.Count == 0)
                Add("activity.skills.required", path, "At least one skill value is required.");
            foreach (var (skill, value) in values)
            {
                if (!SkillNames.Contains(skill))
                    Add("activity.skill.unknown", $"{path}.{skill}", $"Unknown skill '{skill}'.");
                ValidateNonNegative(value, $"{path}.{skill}");
            }
        }

        void Add(string code, string path, string message) =>
            errors.Add(new ActivityContentValidationError(code, path, message));
    }
}
