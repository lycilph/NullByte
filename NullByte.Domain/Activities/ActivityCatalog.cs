using System.Collections.Immutable;

namespace NullByte.Domain.Activities;

/// <summary>Static activity definitions, separate from player-specific activity state.</summary>
public sealed class ActivityCatalog
{
    public ActivityCatalog(
        ImmutableArray<Course> courses,
        ImmutableArray<Facility> facilities,
        ImmutableArray<Company> companies,
        ImmutableArray<Crime> crimes)
    {
        if (courses.IsDefault || facilities.IsDefault || companies.IsDefault || crimes.IsDefault)
        {
            throw new ArgumentException("Activity catalogue collections must be initialized.");
        }

        Courses = courses;
        Facilities = facilities;
        Companies = companies;
        Crimes = crimes;
    }

    public ImmutableArray<Course> Courses { get; }
    public ImmutableArray<Facility> Facilities { get; }
    public ImmutableArray<Company> Companies { get; }
    public ImmutableArray<Crime> Crimes { get; }

    /// <summary>An explicitly selected empty catalogue for tests and runtimes with no activity content.</summary>
    public static ActivityCatalog Empty { get; } = new([], [], [], []);


}
