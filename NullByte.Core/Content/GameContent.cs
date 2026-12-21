using System.Collections.Immutable;

namespace NullByte.Core.Content;

public sealed record GameContent
{
    public const string FirstHackEntryId = "entries.first-hack";
    public const string FirstScanEntryId = "entries.first-scan";

    public static GameContent Starter { get; } = new()
    {
        NarrativeEntries =
        [
            new NarrativeEntryDefinition(
                FirstHackEntryId,
                "First successful breach on {TargetHostname}. Something is listening back."),
            new NarrativeEntryDefinition(
                FirstScanEntryId,
                "You have opened the door to a wider world, you can now <connect> to other servers.")
        ],
        StudyFacilities =
        [
            new StudyFacilityDefinition("rothman-university", "Rothman University", 1d, 1m),
            new StudyFacilityDefinition("summit-university", "Summit University", 2d, 3m)
        ],
        StudyCourses =
        [
            new StudyCourseDefinition(
                "computer-science",
                "Computer Science",
                0m,
                0.5d,
                ["rothman-university"]),
            new StudyCourseDefinition(
                "algorithms",
                "Algorithms",
                40m,
                2d)
        ]
    };

    public ImmutableArray<NarrativeEntryDefinition> NarrativeEntries { get; init; } = [];

    public ImmutableArray<StudyFacilityDefinition> StudyFacilities { get; init; } = [];

    public ImmutableArray<StudyCourseDefinition> StudyCourses { get; init; } = [];

    public NarrativeEntryDefinition? FindNarrativeEntry(string id) =>
        NarrativeEntries.FirstOrDefault(entry =>
            entry is not null && string.Equals(entry.Id, id, StringComparison.Ordinal));

    public StudyFacilityDefinition? FindStudyFacility(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : StudyFacilities.FirstOrDefault(facility =>
                string.Equals(facility.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public StudyCourseDefinition? FindStudyCourse(string id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : StudyCourses.FirstOrDefault(course =>
                string.Equals(course.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    internal void Validate()
    {
        var entryIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in NarrativeEntries)
        {
            if (entry is null)
                throw new ArgumentException("Narrative entries cannot contain null values.", nameof(NarrativeEntries));
            if (string.IsNullOrWhiteSpace(entry.Id))
                throw new ArgumentException("Narrative entry IDs must be non-empty.", nameof(NarrativeEntries));
            if (!entryIds.Add(entry.Id))
                throw new ArgumentException($"Duplicate narrative entry ID '{entry.Id}'.", nameof(NarrativeEntries));
            if (entry.TextTemplate is null)
                throw new ArgumentException($"Narrative entry '{entry.Id}' requires a text template.", nameof(NarrativeEntries));
        }

        ValidateStudyContent();
    }

    private void ValidateStudyContent()
    {
        var facilityIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var facility in StudyFacilities)
        {
            if (facility is null)
                throw new ArgumentException("Study facilities cannot contain null values.", nameof(StudyFacilities));
            if (string.IsNullOrWhiteSpace(facility.Id) || facility.Id != facility.Id.Trim())
                throw new ArgumentException("Study facility IDs must be non-empty and trimmed.", nameof(StudyFacilities));
            if (!facilityIds.Add(facility.Id))
                throw new ArgumentException($"Duplicate study facility ID '{facility.Id}'.", nameof(StudyFacilities));
            if (string.IsNullOrWhiteSpace(facility.Name))
                throw new ArgumentException($"Study facility '{facility.Id}' requires a name.", nameof(StudyFacilities));
            if (!double.IsFinite(facility.ExperienceMultiplier) || facility.ExperienceMultiplier <= 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyFacilities),
                    $"Study facility '{facility.Id}' experience multiplier must be finite and positive.");
            }
            if (facility.CostMultiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyFacilities),
                    $"Study facility '{facility.Id}' cost multiplier must be positive.");
            }
        }

        var courseIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var course in StudyCourses)
        {
            if (course is null)
                throw new ArgumentException("Study courses cannot contain null values.", nameof(StudyCourses));
            if (string.IsNullOrWhiteSpace(course.Id) || course.Id != course.Id.Trim())
                throw new ArgumentException("Study course IDs must be non-empty and trimmed.", nameof(StudyCourses));
            if (!courseIds.Add(course.Id))
                throw new ArgumentException($"Duplicate study course ID '{course.Id}'.", nameof(StudyCourses));
            if (string.IsNullOrWhiteSpace(course.Name))
                throw new ArgumentException($"Study course '{course.Id}' requires a name.", nameof(StudyCourses));
            if (course.CostPerSecond < 0m)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyCourses),
                    $"Study course '{course.Id}' cost per second cannot be negative.");
            }
            if (!double.IsFinite(course.HackingExperiencePerSecond) || course.HackingExperiencePerSecond < 0d)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(StudyCourses),
                    $"Study course '{course.Id}' hacking experience per second must be finite and non-negative.");
            }

            var allowedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (course.AllowedFacilityIds.IsDefault)
                continue;
            foreach (var facilityId in course.AllowedFacilityIds)
            {
                if (string.IsNullOrWhiteSpace(facilityId))
                    throw new ArgumentException($"Study course '{course.Id}' contains an empty allowed facility ID.", nameof(StudyCourses));
                if (!allowedIds.Add(facilityId))
                    throw new ArgumentException(
                        $"Study course '{course.Id}' contains duplicate allowed facility ID '{facilityId}'.",
                        nameof(StudyCourses));
                if (!facilityIds.Contains(facilityId))
                {
                    throw new ArgumentException(
                        $"Study course '{course.Id}' references unknown facility '{facilityId}'.",
                        nameof(StudyCourses));
                }
            }
        }
    }
}
