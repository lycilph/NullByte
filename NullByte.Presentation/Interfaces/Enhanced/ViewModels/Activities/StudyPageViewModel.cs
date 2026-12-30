using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class StudyPageViewModel : ActivityPageViewModel
{
    private readonly IReadOnlyDictionary<string, IReadOnlyList<LectureDefinition>> lectures;
    private readonly ActivityRateTracker rateTracker = new();
    private readonly Dictionary<string, FacilityQueryResult> facilities = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, CourseQueryResult> courses = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<CourseQueryResult> courseCatalog = [];
    private ActivityView? currentActivity;
    private ActivityTarget? lastTarget;

    public StudyPageViewModel(
        IGameSession session,
        ActivityPresenter activity,
        IDispatcher dispatcher,
        IReadOnlyDictionary<string, IReadOnlyList<LectureDefinition>>? lectures = null)
        : base(session, activity, dispatcher)
    {
        Title = "Study";
        this.lectures = lectures ?? DecryptionStream.LoadEmbeddedLectures();
    }

    public ObservableCollection<StudyCourseViewModel> Courses { get; } = [];

    [ObservableProperty]
    public partial string StreamText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string HackingProgressText { get; set; } = "Hacking level 1";

    [ObservableProperty]
    public partial double HackingProgress { get; set; }

    [ObservableProperty]
    public partial bool IsStreamRunning { get; set; }

    protected override void OnActivated()
    {
        if (Session.Current.Activity?.Target is ActivityTarget.Study study)
            RequestVenueSelection(study.FacilityId);
    }

    protected override void OnDeactivated()
    {
        rateTracker.Reset();
    }

    protected override void OnRuntimeReplaced()
    {
        rateTracker.Reset();
        currentActivity = null;
        lastTarget = null;
        facilities.Clear();
        courses = new Dictionary<string, CourseQueryResult>(StringComparer.OrdinalIgnoreCase);
        courseCatalog = [];
        Courses.Clear();
        SetVenues([]);
        StreamText = string.Empty;
        IsStreamRunning = false;
        SetContextStatus(string.Empty);
        Title = "Study";
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Study;

    protected override void OnSharedActivityChanged(string? propertyName)
    {
        if (propertyName is nameof(ActivityPresenter.IsBusy)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.Target))
        {
            UpdateCourseRows();
        }
    }

    protected override void OnBusyChanged() => UpdateCourseRows();

    protected override void HandleSelectedVenueChanged(VenueViewModel? venue)
    {
        UpdateCourseRows();
        UpdateStream();
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        var facilityList = catalog.Facilities
            .Where(facility => facility.Kind == FacilityKind.University)
            .ToArray();
        facilities.Clear();
        foreach (var facility in facilityList)
            facilities[facility.Id] = facility;

        courseCatalog = catalog.Courses
            .Where(course => course.Kind == FacilityKind.University)
            .ToArray();
        courses = courseCatalog.ToDictionary(course => course.Id, StringComparer.OrdinalIgnoreCase);

        var venueRows = facilityList
            .Select(facility => new VenueViewModel(
                facility.Id,
                facility.Name,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{facility.ExperienceMultiplier:0.##}× XP, {facility.CostMultiplier:0.##}× cost")))
            .ToArray();
        SetVenues(venueRows);
        ReconcileCourses();
        UpdateCourseRows();
        UpdateStream();
    }

    protected override void ApplyView(GameView view)
    {
        currentActivity = view.Activity;
        UpdateHackingProgress(view.Player);

        var currentTarget = view.Activity?.Target;
        if (currentTarget is ActivityTarget.Study study && !Equals(currentTarget, lastTarget))
            RequestVenueSelection(study.FacilityId);
        lastTarget = currentTarget;

        UpdateRateTracker();
        UpdateCourseRows();
        UpdateStream();
    }

    [RelayCommand]
    private async Task ToggleCourseAsync(string? courseId)
    {
        if (string.IsNullOrWhiteSpace(courseId) || !IsActive)
            return;
        var row = Courses.FirstOrDefault(course =>
            string.Equals(course.Id, courseId, StringComparison.OrdinalIgnoreCase));
        if (row is null || !row.CanClick)
            return;

        if (row.IsRunning)
        {
            await Activity.StopCommand.ExecuteAsync(null);
            return;
        }

        if (SelectedVenue is not { } venue || Activity.HasActivity || IsInteractionBusy)
            return;

        await StartAsync(
            new StartStudyCommand(courseId, venue.Id, ActivityMode.Focused),
            failureFallback: "Unable to start the course.");
    }

    private void ReconcileCourses()
    {
        var existing = Courses.ToDictionary(course => course.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = courseCatalog.Select(course => course.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Courses.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Courses[index].Id))
            {
                existing.Remove(Courses[index].Id);
                Courses.RemoveAt(index);
            }
        }

        for (var index = 0; index < courseCatalog.Count; index++)
        {
            var course = courseCatalog[index];
            if (!existing.TryGetValue(course.Id, out var row))
            {
                row = new StudyCourseViewModel(course.Id, course.Name);
                existing[course.Id] = row;
                Courses.Insert(index, row);
            }
            else
            {
                row.Name = course.Name;
                var currentIndex = Courses.IndexOf(row);
                if (currentIndex != index)
                    Courses.Move(currentIndex, index);
            }
        }
    }

    private void UpdateHackingProgress(PlayerView player)
    {
        var skill = player.Skills.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, SkillIds.Hacking, StringComparison.Ordinal));
        if (skill is null)
        {
            HackingProgress = 0d;
            HackingProgressText = $"Hacking level {player.HackingLevel}";
            return;
        }

        var span = skill.ExperienceForNextLevel - skill.LevelStartExperience;
        HackingProgress = span > 0d
            ? Math.Clamp((skill.Experience - skill.LevelStartExperience) / span, 0d, 1d)
            : 0d;
        HackingProgressText = string.Create(
            CultureInfo.InvariantCulture,
            $"Hacking level {skill.Level}, {HackingProgress * 100d:0}% to level {skill.Level + 1}");
    }

    private void UpdateRateTracker()
    {
        if (currentActivity?.Target is ActivityTarget.Study study &&
            courses.TryGetValue(study.CourseId, out var course) &&
            course.Offers.FirstOrDefault(offer =>
                string.Equals(offer.FacilityId, study.FacilityId, StringComparison.OrdinalIgnoreCase)) is { } offer &&
            GetPrimarySkill(offer) is { } skillId)
        {
            var experience = currentActivity.ExperienceGained.GetValueOrDefault(skillId);
            rateTracker.Observe(currentActivity.Target, skillId, currentActivity.Elapsed, experience);
            return;
        }

        rateTracker.Reset();
    }

    private void UpdateCourseRows()
    {
        if (Courses.Count == 0)
            return;

        var running = currentActivity?.Target as ActivityTarget.Study;
        foreach (var row in Courses)
        {
            if (!courses.TryGetValue(row.Id, out var course))
                continue;

            var offer = SelectedVenue is null
                ? null
                : course.Offers.FirstOrDefault(candidate =>
                    string.Equals(candidate.FacilityId, SelectedVenue.Id, StringComparison.OrdinalIgnoreCase));
            var isRunning = running is not null &&
                string.Equals(running.CourseId, row.Id, StringComparison.OrdinalIgnoreCase) &&
                SelectedVenue is not null &&
                string.Equals(running.FacilityId, SelectedVenue.Id, StringComparison.OrdinalIgnoreCase);
            var state = isRunning
                ? StudyCourseState.Decrypting
                : currentActivity is not null
                    ? StudyCourseState.Busy
                    : offer is null
                        ? StudyCourseState.Locked
                        : StudyCourseState.Open;

            row.RateText = FormatRate(row, offer, isRunning);
            row.CostText = offer is null ? "—" : FormatCost(offer.CostPerSecond);
            row.StateText = state switch
            {
                StudyCourseState.Decrypting => "Decrypting",
                StudyCourseState.Busy => "Busy",
                StudyCourseState.Locked => FormatLocked(course),
                _ => "Open stream"
            };
            row.IsRunning = state == StudyCourseState.Decrypting;
            row.IsLocked = state == StudyCourseState.Locked;
            row.CanClick = !IsInteractionBusy && state is StudyCourseState.Open or StudyCourseState.Decrypting;
        }
    }

    private string FormatRate(StudyCourseViewModel row, CourseOfferQueryResult? offer, bool isRunning)
    {
        if (offer is null)
            return "—";
        var skillId = GetPrimarySkill(offer);
        if (skillId is null)
            return "—";
        var rate = offer.ExperiencePerSecond.GetValueOrDefault(skillId);
        var mode = "Focused";
        if (isRunning && rateTracker.Rate is { } effective)
        {
            rate = effective;
            mode = "Active";
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"+{rate:0.##} {SkillIds.GetDisplayName(skillId)} XP/s · {mode}");
    }

    private string FormatLocked(CourseQueryResult course)
    {
        var allowed = course.Offers
            .Select(offer => facilities.TryGetValue(offer.FacilityId, out var facility) ? facility.Name : null)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return allowed.Length == 1 ? $"{allowed[0]} only" : "Not offered here";
    }

    private void UpdateStream()
    {
        var activity = currentActivity;
        if (activity?.Target is ActivityTarget.Study study)
        {
            var course = courses.GetValueOrDefault(study.CourseId);
            Title = course is not null ? $"{course.Name} stream" : "Study";
            lectures.TryGetValue(study.CourseId, out var lectureList);
            StreamText = DecryptionStream.RenderCourse(lectureList, activity.Elapsed);
            IsStreamRunning = true;
            UpdateContextStatus(activity, study);
            return;
        }

        Title = "Study";
        IsStreamRunning = false;
        var venueName = SelectedVenue?.Name ?? "the selected university";
        StreamText = activity is null
            ? $"{venueName}\n\nSelect a course to open a stream"
            : $"{venueName}\n\nAnother activity is running.";
        SetContextStatus(activity is null
            ? "Select a course to open a stream."
            : "Another activity is running.");
    }

    private void UpdateContextStatus(ActivityView activity, ActivityTarget.Study study)
    {
        if (!courses.TryGetValue(study.CourseId, out var course))
        {
            SetContextStatus("Decrypting stream.");
            return;
        }

        var offer = course.Offers.FirstOrDefault(candidate =>
            string.Equals(candidate.FacilityId, study.FacilityId, StringComparison.OrdinalIgnoreCase));
        if (offer is null)
        {
            SetContextStatus("Decrypting stream.");
            return;
        }

        var skillId = GetPrimarySkill(offer);
        var rate = skillId is null
            ? offer.ExperiencePerSecond.Values.FirstOrDefault()
            : rateTracker.Rate ?? offer.ExperiencePerSecond.GetValueOrDefault(skillId);
        SetContextStatus(string.Create(
            CultureInfo.InvariantCulture,
            $"Decrypting at +{rate:0.##} {(skillId is null ? "XP" : SkillIds.GetDisplayName(skillId))}/s. Tuition {FormatCost(offer.CostPerSecond)}. Select the running course to disconnect."));
    }

    private static string? GetPrimarySkill(CourseOfferQueryResult offer) =>
        offer.ExperiencePerSecond
            .Where(pair => pair.Value > 0d && SkillIds.IsKnown(pair.Key))
            .Select(pair => pair.Key)
            .FirstOrDefault();

    private static string FormatCost(decimal cost) =>
        cost == 0m
            ? "Free"
            : string.Create(CultureInfo.InvariantCulture, $"${cost:0.##}/s");
}
