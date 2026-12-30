using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class TrainingPageViewModel : ActivityPageViewModel
{
    private static readonly (string SkillId, string RegionName)[] BodyMap =
    [
        (SkillIds.Strength, "Arms"),
        (SkillIds.Defense, "Torso"),
        (SkillIds.Dexterity, "Hands"),
        (SkillIds.Agility, "Legs")
    ];

    private readonly ActivityRateTracker rateTracker = new();
    private readonly Dictionary<string, TrainingSkillViewModel> skillsById;
    private readonly Dictionary<string, FacilityQueryResult> facilities = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> courseSkills = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SkillView> skillViews = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<CourseQueryResult> trainingCourses = [];
    private ActivityView? currentActivity;
    private ActivityTarget? lastTrainingTarget;
    private string? pendingSkillId;
    private bool hasCatalog;

    public TrainingPageViewModel(
        IGameSession session,
        ActivityPresenter activity,
        IDispatcher dispatcher)
        : base(session, activity, dispatcher)
    {
        Title = "Biometric scan";
        Skills = BodyMap
            .Select(entry => new TrainingSkillViewModel(
                entry.SkillId,
                SkillIds.GetDisplayName(entry.SkillId),
                entry.RegionName))
            .ToArray();
        skillsById = Skills.ToDictionary(skill => skill.SkillId, StringComparer.OrdinalIgnoreCase);
        BodyScan = new BodyScanViewModel(
            skillsById[SkillIds.Strength],
            skillsById[SkillIds.Defense],
            skillsById[SkillIds.Dexterity],
            skillsById[SkillIds.Agility]);
        SelectedSkill = Skills[0];
    }

    public IReadOnlyList<TrainingSkillViewModel> Skills { get; }

    public BodyScanViewModel BodyScan { get; }

    [ObservableProperty]
    public partial TrainingSkillViewModel? SelectedSkill { get; set; }

    [ObservableProperty]
    public partial string ActionLabel { get; set; } = "Start strength training";

    [ObservableProperty]
    public partial bool IsSelectedSkillRunning { get; set; }

    public void SelectSkillOnActivation(string? skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId) || !skillsById.TryGetValue(skillId, out var row))
            return;

        if (IsActive && hasCatalog)
        {
            pendingSkillId = null;
            SelectedSkill = row;
            return;
        }

        pendingSkillId = row.SkillId;
    }

    protected override void OnActivated()
    {
        if (Session.Current.Activity?.Target is not ActivityTarget.Training training)
            return;

        RequestVenueSelection(training.FacilityId);
        if (pendingSkillId is null && TryGetCourseSkill(training.CourseId, out var skillId))
            SelectedSkill = skillsById[skillId];
    }

    protected override void OnDeactivated()
    {
        rateTracker.Reset();
        UpdateRows();
    }

    protected override void OnRuntimeReplaced()
    {
        rateTracker.Reset();
        currentActivity = null;
        lastTrainingTarget = null;
        pendingSkillId = null;
        facilities.Clear();
        courseSkills.Clear();
        skillViews.Clear();
        trainingCourses = [];
        hasCatalog = false;
        SelectedSkill = Skills[0];
        ResetSkillRows();
        SetVenues([]);
        SetContextStatus(string.Empty);
        Title = "Biometric scan";
        UpdateRows();
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Training;

    protected override void OnSharedActivityChanged(string? propertyName)
    {
        if (propertyName is nameof(ActivityPresenter.IsBusy)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.Target))
        {
            UpdateRows();
            UpdateStatus();
        }
    }

    protected override void OnBusyChanged() => UpdateRows();

    protected override void HandleSelectedVenueChanged(VenueViewModel? venue)
    {
        UpdateRows();
        UpdateStatus();
    }

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        var facilityList = catalog.Facilities
            .Where(facility => facility.Kind == FacilityKind.Gym)
            .ToArray();
        facilities.Clear();
        foreach (var facility in facilityList)
            facilities[facility.Id] = facility;

        var mappedCourses = new List<CourseQueryResult>();
        courseSkills.Clear();
        foreach (var course in catalog.Courses)
        {
            if (course.Kind != FacilityKind.Gym || !TryGetCourseSkill(course, out var skillId))
                continue;
            mappedCourses.Add(course);
            courseSkills[course.Id] = skillId;
        }
        trainingCourses = mappedCourses;
        hasCatalog = true;

        var venueRows = facilityList
            .Select(facility => new VenueViewModel(
                facility.Id,
                facility.Name,
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{facility.ExperienceMultiplier:0.##}× XP, {facility.CostMultiplier:0.##}× cost")))
            .ToArray();
        SetVenues(venueRows);

        ResolveSelection();
        UpdateRateTracker();
        UpdateRows();
        UpdateStatus();
    }

    protected override void ApplyView(GameView view)
    {
        currentActivity = view.Activity;
        UpdatePlayerSkills(view.Player);

        var target = view.Activity?.Target;
        if (target is ActivityTarget.Training training && !Equals(target, lastTrainingTarget))
        {
            RequestVenueSelection(training.FacilityId);
            if (pendingSkillId is null && TryGetCourseSkill(training.CourseId, out var skillId))
                SelectedSkill = skillsById[skillId];
        }
        lastTrainingTarget = target;

        UpdateRateTracker();
        UpdateRows();
        UpdateStatus();
    }

    [RelayCommand]
    private void SelectSkill(string? skillId)
    {
        if (string.IsNullOrWhiteSpace(skillId) || !skillsById.TryGetValue(skillId, out var row))
            return;

        pendingSkillId = null;
        if (ReferenceEquals(SelectedSkill, row))
        {
            UpdateRows();
            UpdateStatus();
            return;
        }
        SelectedSkill = row;
    }

    [RelayCommand(CanExecute = nameof(CanToggleTraining))]
    private async Task ToggleTrainingAsync()
    {
        if (!CanToggleTraining() || SelectedSkill is not { } selected)
            return;

        if (IsSelectedSkillRunning)
        {
            await Activity.StopCommand.ExecuteAsync(null);
            return;
        }

        if (Activity.HasActivity || IsInteractionBusy)
            return;
        if (!TryFindOffer(selected.SkillId, out var course, out _) || SelectedVenue is null)
            return;

        await StartAsync(
            new StartTrainingCommand(course.Id, SelectedVenue.Id, ActivityMode.Focused),
            failureFallback: "Unable to start training.");
    }

    private bool CanToggleTraining() =>
        IsActive &&
        SelectedSkill is not null &&
        !IsInteractionBusy &&
        (IsSelectedSkillRunning || (!Activity.HasActivity && SelectedSkillHasOffer()));

    private bool SelectedSkillHasOffer() =>
        SelectedSkill is not null && TryFindOffer(SelectedSkill.SkillId, out _, out _);

    private void ResolveSelection()
    {
        string? requestedSkillId = null;
        if (!string.IsNullOrWhiteSpace(pendingSkillId) && skillsById.ContainsKey(pendingSkillId))
        {
            requestedSkillId = pendingSkillId;
            pendingSkillId = null;
        }
        else if ((currentActivity ?? Session.Current.Activity)?.Target is ActivityTarget.Training training &&
                 TryGetCourseSkill(training.CourseId, out var runningSkillId))
        {
            requestedSkillId = runningSkillId;
        }

        var target = requestedSkillId ?? SelectedSkill?.SkillId;
        var row = target is not null && skillsById.TryGetValue(target, out var existing)
            ? existing
            : Skills[0];
        if (!ReferenceEquals(SelectedSkill, row))
        {
            SelectedSkill = row;
            return;
        }

        foreach (var skill in Skills)
            skill.IsSelected = ReferenceEquals(skill, row);
    }

    private void ResetSkillRows()
    {
        skillViews.Clear();
        foreach (var row in Skills)
        {
            row.Level = 1;
            row.Progress = 0d;
            row.LevelText = $"{row.DisplayName}, level 1";
            row.ProgressText = "0% to level 2";
            row.SummaryText = $"{row.RegionName} · next in —";
            row.RateText = $"{row.DisplayName} rate unavailable";
            row.AutomationName = $"{row.RegionName}, {row.DisplayName.ToLowerInvariant()} level 1";
            row.IsTraining = false;
            row.IsUnavailable = false;
        }
    }

    private void UpdatePlayerSkills(PlayerView player)
    {
        skillViews.Clear();
        foreach (var row in Skills)
        {
            var skill = player.Skills.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, row.SkillId, StringComparison.OrdinalIgnoreCase));
            if (skill is null)
            {
                row.Level = 1;
                row.Progress = 0d;
                row.ProgressText = "0% to level 2";
                continue;
            }

            skillViews[row.SkillId] = skill;
            row.Level = skill.Level;
            row.Progress = SkillProgress.Calculate(skill);
            row.ProgressText = string.Create(
                CultureInfo.InvariantCulture,
                $"{row.Progress * 100d:0}% to level {skill.Level + 1}");
        }
    }

    private void UpdateRateTracker()
    {
        if (currentActivity?.Target is ActivityTarget.Training training &&
            TryGetCourseSkill(training.CourseId, out var skillId))
        {
            var experience = currentActivity.ExperienceGained.GetValueOrDefault(skillId);
            rateTracker.Observe(training, skillId, currentActivity.Elapsed, experience);
            return;
        }

        rateTracker.Reset();
    }

    private void UpdateRows()
    {
        var runningTarget = currentActivity?.Target as ActivityTarget.Training;
        string? runningSkillId = null;
        if (runningTarget is not null)
            TryGetCourseSkill(runningTarget.CourseId, out runningSkillId);

        var selectedVenueName = SelectedVenue?.Name ?? "the selected gym";
        foreach (var row in Skills)
        {
            var hasOffer = TryFindOffer(row.SkillId, out _, out var offer);
            var isTraining = string.Equals(runningSkillId, row.SkillId, StringComparison.Ordinal);
            row.IsSelected = ReferenceEquals(row, SelectedSkill);
            row.IsTraining = isTraining;
            row.IsUnavailable = hasCatalog && !hasOffer;
            row.LevelText = $"{row.DisplayName}, level {row.Level}";

            if (!hasCatalog)
            {
                row.ProgressText = "0% to level 2";
                row.SummaryText = $"{row.RegionName} · next in —";
                row.RateText = $"{row.DisplayName} rate unavailable";
                row.AutomationName = $"{row.RegionName}, {row.DisplayName.ToLowerInvariant()} level {row.Level}";
                continue;
            }

            double? rate = null;
            var mode = "Focused";
            if (hasOffer)
                rate = offer.ExperiencePerSecond.GetValueOrDefault(row.SkillId);
            if (isTraining && rateTracker.Rate is { } effective)
            {
                rate = effective;
                mode = "Active";
            }

            var hasSkillView = skillViews.TryGetValue(row.SkillId, out var skillView);
            if (hasSkillView && skillView is not null)
            {
                row.ProgressText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{row.Progress * 100d:0}% to level {skillView.Level + 1}");
            }
            var eta = hasSkillView && skillView is not null
                ? SkillProgress.Eta(skillView, rate)
                : null;
            row.SummaryText = hasOffer
                ? $"{row.RegionName} · next in {FormatEta(eta)}"
                : $"{row.RegionName} · Not offered at {selectedVenueName}";
            if (hasOffer && rate is { } currentRate)
            {
                row.RateText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"+{currentRate:0.##} {row.DisplayName} XP/s · {mode}");
            }
            else if (isTraining && rate is { } activeRate)
            {
                row.RateText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"+{activeRate:0.##} {row.DisplayName} XP/s · {mode}");
            }
            else
            {
                row.RateText = $"{row.DisplayName} rate unavailable";
            }

            row.AutomationName = BuildAutomationName(row, hasOffer ? null : selectedVenueName, isTraining);
        }

        UpdateSelectedAction(runningSkillId);
    }

    private void UpdateSelectedAction(string? runningSkillId)
    {
        var selected = SelectedSkill;
        var hasSelectedOffer = selected is not null && TryFindOffer(selected.SkillId, out _, out _);
        var selectedIsRunning = selected is not null &&
            string.Equals(runningSkillId, selected.SkillId, StringComparison.Ordinal) &&
            hasSelectedOffer;
        IsSelectedSkillRunning = selectedIsRunning;

        if (selected is null)
        {
            ActionLabel = "Select a skill";
        }
        else
        {
            var skillName = selected.DisplayName.ToLowerInvariant();
            ActionLabel = selectedIsRunning
                ? $"Stop {skillName} training"
                : $"Start {skillName} training";
        }

        ToggleTrainingCommand.NotifyCanExecuteChanged();
    }

    private void UpdateStatus()
    {
        if (!hasCatalog)
        {
            SetContextStatus(string.Empty);
            return;
        }

        var activity = currentActivity;
        if (activity?.Target is ActivityTarget.Training training)
        {
            if (!TryGetCourseSkill(training.CourseId, out var skillId) ||
                !skillsById.TryGetValue(skillId, out var runningRow))
            {
                SetContextStatus("Training in progress.");
                return;
            }

            var facilityName = facilities.TryGetValue(training.FacilityId, out var facility)
                ? facility.Name
                : activity.Label.Detail;
            var runningCourse = trainingCourses.FirstOrDefault(course =>
                string.Equals(course.Id, training.CourseId, StringComparison.OrdinalIgnoreCase));
            var offer = runningCourse?.Offers.FirstOrDefault(candidate =>
                string.Equals(candidate.FacilityId, training.FacilityId, StringComparison.OrdinalIgnoreCase));
            var rate = rateTracker.Rate ??
                offer?.ExperiencePerSecond.GetValueOrDefault(runningRow.SkillId);
            if (offer is not null && rate is { } currentRate)
            {
                SetContextStatus(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{runningRow.RegionName} under load: +{currentRate:0.##} {runningRow.DisplayName.ToLowerInvariant()}/s at {facilityName}, {FormatCost(offer.CostPerSecond)}"));
            }
            else
            {
                SetContextStatus($"{runningRow.RegionName} under load at {facilityName}.");
            }
            return;
        }

        if (activity is not null)
        {
            SetContextStatus($"Another activity is running: {ActivityDisplay.Label(activity)}.");
            return;
        }

        var selected = SelectedSkill;
        if (selected is null)
        {
            SetContextStatus(string.Empty);
            return;
        }

        if (!TryFindOffer(selected.SkillId, out _, out var selectedOffer))
        {
            SetContextStatus(string.Create(
                CultureInfo.InvariantCulture,
                $"{selected.DisplayName} is not offered at {SelectedVenue?.Name ?? "the selected gym"}."));
            return;
        }

        var selectedRate = selectedOffer.ExperiencePerSecond.GetValueOrDefault(selected.SkillId);
        SetContextStatus(string.Create(
            CultureInfo.InvariantCulture,
            $"{selected.RegionName} ready: +{selectedRate:0.##} {selected.DisplayName} XP/s · Focused at {SelectedVenue?.Name ?? "the selected gym"}, {FormatCost(selectedOffer.CostPerSecond)}. Press start to begin training."));
    }

    private bool TryFindOffer(string skillId, out CourseQueryResult course, out CourseOfferQueryResult offer)
    {
        course = null!;
        offer = null!;
        if (SelectedVenue is null)
            return false;

        foreach (var candidate in trainingCourses)
        {
            if (!courseSkills.TryGetValue(candidate.Id, out var candidateSkill) ||
                !string.Equals(candidateSkill, skillId, StringComparison.Ordinal))
            {
                continue;
            }

            var candidateOffer = candidate.Offers.FirstOrDefault(candidateOffer =>
                string.Equals(candidateOffer.FacilityId, SelectedVenue.Id, StringComparison.OrdinalIgnoreCase));
            if (candidateOffer is null)
                continue;

            course = candidate;
            offer = candidateOffer;
            return true;
        }

        return false;
    }

    private bool TryGetCourseSkill(string? courseId, out string skillId)
    {
        skillId = string.Empty;
        if (string.IsNullOrWhiteSpace(courseId) ||
            !courseSkills.TryGetValue(courseId, out var mapped) ||
            string.IsNullOrWhiteSpace(mapped))
        {
            return false;
        }

        skillId = mapped;
        return true;
    }

    private static bool TryGetCourseSkill(CourseQueryResult course, out string skillId)
    {
        skillId = string.Empty;
        string? mappedSkill = null;
        foreach (var offer in course.Offers)
        {
            string? offerSkill = null;
            foreach (var (skill, rate) in offer.ExperiencePerSecond)
            {
                if (rate <= 0d || !SkillIds.IsKnown(skill))
                    continue;
                if (offerSkill is not null && !string.Equals(offerSkill, skill, StringComparison.Ordinal))
                    return false;
                offerSkill = skill;
            }

            if (offerSkill is null)
                return false;
            if (mappedSkill is not null && !string.Equals(mappedSkill, offerSkill, StringComparison.Ordinal))
                return false;
            mappedSkill = offerSkill;
        }

        if (mappedSkill is null)
            return false;
        skillId = mappedSkill;
        return true;
    }

    private static string BuildAutomationName(
        TrainingSkillViewModel row,
        string? unavailableVenue,
        bool isTraining)
    {
        var name = $"{row.RegionName}, {row.DisplayName.ToLowerInvariant()} level {row.Level}";
        if (isTraining)
            name += ", training";
        if (unavailableVenue is not null)
            name += $", not offered at {unavailableVenue}";
        return name;
    }

    private static string FormatEta(TimeSpan? eta)
    {
        if (eta is null)
            return "—";

        var totalSeconds = Math.Max(0, (long)Math.Ceiling(eta.Value.TotalSeconds));
        var rounded = TimeSpan.FromSeconds(totalSeconds);
        return rounded.TotalHours >= 1d
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{(int)rounded.TotalHours:00}:{rounded.Minutes:00}:{rounded.Seconds:00}")
            : rounded.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
    }

    private static string FormatCost(decimal cost) =>
        cost == 0m
            ? "Free"
            : string.Create(CultureInfo.InvariantCulture, $"${cost:0.##}/s");

    partial void OnSelectedSkillChanged(TrainingSkillViewModel? value)
    {
        foreach (var skill in Skills)
            skill.IsSelected = ReferenceEquals(skill, value);

        UpdateRows();
        UpdateStatus();
    }
}
