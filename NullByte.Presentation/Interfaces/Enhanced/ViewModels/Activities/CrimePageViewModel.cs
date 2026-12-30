using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Content;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class CrimePageViewModel : ActivityPageViewModel
{
    private readonly Func<string, Task<bool>>? showTrainingForSkill;
    private readonly Func<string, Task<bool>>? showStudyForSkill;
    private readonly Dictionary<string, CrimeQueryResult> crimesById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SkillView> skillViews = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> trainingSkills = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> studySkills = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<CrimeQueryResult> crimeCatalog = [];
    private ActivityView? currentActivity;
    private ActivityTarget? lastCrimeTarget;
    private string? pendingCrimeId;
    private string? weakSpotSkillId;
    private ShortcutKind shortcutKind;
    private bool hasCatalog;
    private bool hasLearnUnlock;

    public CrimePageViewModel(
        IGameSession session,
        ActivityPresenter activity,
        IDispatcher dispatcher,
        Func<string, Task<bool>>? showTrainingForSkill = null,
        Func<string, Task<bool>>? showStudyForSkill = null)
        : base(session, activity, dispatcher)
    {
        this.showTrainingForSkill = showTrainingForSkill;
        this.showStudyForSkill = showStudyForSkill;
        Title = "Dossier";
    }

    public ObservableCollection<CrimeJobViewModel> Crimes { get; } = [];

    public ObservableCollection<CrimeOddsViewModel> Odds { get; } = [];

    [ObservableProperty]
    public partial CrimeJobViewModel? SelectedCrime { get; set; }

    [ObservableProperty]
    public partial string SelectedCrimeName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SelectedCrimeDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RiskText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PayoutText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SuccessChanceText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DurationText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string AveragePayoutText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SuccessXpText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string FailureXpText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActualEarnedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowActualEarned { get; set; }

    [ObservableProperty]
    public partial bool ShowAttemptBar { get; set; }

    [ObservableProperty]
    public partial double AttemptProgress { get; set; }

    [ObservableProperty]
    public partial string AttemptText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ActionLabel { get; set; } = "Start job";

    [ObservableProperty]
    public partial bool IsSelectedCrimeRunning { get; set; }

    [ObservableProperty]
    public partial bool HasWeakSpot { get; set; }

    [ObservableProperty]
    public partial string WeakSpotText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WeakSpotDetail { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WeakSpotActionLabel { get; set; } = string.Empty;

    protected override void OnActivated()
    {
        hasLearnUnlock = HasLearnUnlock(Session.Current);
        if (Session.Current.Activity?.Target is ActivityTarget.Crime crime)
            RequestCrimeSelection(crime.CrimeId);
    }

    protected override void OnRuntimeReplaced()
    {
        currentActivity = null;
        lastCrimeTarget = null;
        pendingCrimeId = null;
        weakSpotSkillId = null;
        shortcutKind = ShortcutKind.None;
        crimesById.Clear();
        skillViews.Clear();
        trainingSkills.Clear();
        studySkills.Clear();
        crimeCatalog = [];
        hasCatalog = false;
        hasLearnUnlock = false;
        Crimes.Clear();
        Odds.Clear();
        SelectedCrime = null;
        ClearDossier();
        SetContextStatus(string.Empty);
        Title = "Dossier";
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.Crime;

    protected override void OnSharedActivityChanged(string? propertyName)
    {
        if (propertyName is nameof(ActivityPresenter.IsBusy)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.Target)
            or nameof(ActivityPresenter.IsBlocking))
        {
            UpdateJobRows();
            UpdateDossier();
            UpdateStatus();
        }
    }

    protected override void OnBusyChanged() => UpdateDossier();

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        crimeCatalog = CrimeAdvisor.Sort(catalog.Crimes);
        crimesById.Clear();
        foreach (var crime in crimeCatalog)
            crimesById[crime.Id] = crime;

        trainingSkills.Clear();
        studySkills.Clear();
        foreach (var course in catalog.Courses)
        {
            if (course.Kind == FacilityKind.Gym)
            {
                if (TryGetTrainingCourseSkill(course, out var skillId))
                    trainingSkills.Add(skillId);
                continue;
            }

            if (course.Kind != FacilityKind.University)
                continue;
            foreach (var offer in course.Offers)
            {
                foreach (var (skillId, rate) in offer.ExperiencePerSecond)
                {
                    if (rate > 0d && SkillIds.IsKnown(skillId))
                        studySkills.Add(skillId);
                }
            }
        }

        hasCatalog = true;
        hasLearnUnlock = HasLearnUnlock(Session.Current);
        ReconcileCrimes();
        ResolveCrimeSelection();
        UpdateJobRows();
        UpdateDossier();
        UpdateStatus();
    }

    protected override void ApplyView(GameView view)
    {
        currentActivity = view.Activity;
        UpdateSkillViews(view.Player);
        hasLearnUnlock = HasLearnUnlock(view);

        var target = view.Activity?.Target;
        if (target is ActivityTarget.Crime crime && !Equals(target, lastCrimeTarget))
            RequestCrimeSelection(crime.CrimeId);
        lastCrimeTarget = target;

        UpdateJobRows();
        UpdateDossier();
        UpdateStatus();
    }

    [RelayCommand]
    private void SelectCrime(CrimeJobViewModel? crime)
    {
        if (crime is not null)
            SelectedCrime = crime;
    }

    [RelayCommand(CanExecute = nameof(CanToggleCrime))]
    private async Task ToggleCrimeAsync()
    {
        if (!CanToggleCrime() || SelectedCrime is not { } selected)
            return;

        if (IsSelectedCrimeRunning)
        {
            await Activity.StopCommand.ExecuteAsync(null);
            return;
        }

        if (Activity.HasActivity || IsInteractionBusy)
            return;

        await StartAsync(
            new StartCrimeCommand(selected.Id),
            failureFallback: "Unable to start the job.");
    }

    private bool CanToggleCrime() =>
        IsActive &&
        SelectedCrime is not null &&
        !IsInteractionBusy &&
        (IsSelectedCrimeRunning || !Activity.HasActivity);

    [RelayCommand(CanExecute = nameof(CanUseWeakSpot))]
    private async Task UseWeakSpotAsync()
    {
        if (!CanUseWeakSpot() || weakSpotSkillId is null)
            return;

        var action = shortcutKind switch
        {
            ShortcutKind.Training => showTrainingForSkill,
            ShortcutKind.Study => showStudyForSkill,
            _ => null
        };
        if (action is null)
            return;

        if (!await action(weakSpotSkillId))
            SetPageStatus("Unable to open the activity page.");
    }

    private bool CanUseWeakSpot()
    {
        if (!IsActive || !HasWeakSpot || weakSpotSkillId is null || IsInteractionBusy || Activity.IsBlocking)
            return false;
        return shortcutKind switch
        {
            ShortcutKind.Training => showTrainingForSkill is not null,
            ShortcutKind.Study => showStudyForSkill is not null,
            _ => false
        };
    }

    private void RequestCrimeSelection(string? crimeId)
    {
        if (string.IsNullOrWhiteSpace(crimeId))
            return;

        var existing = Crimes.FirstOrDefault(crime =>
            string.Equals(crime.Id, crimeId, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            pendingCrimeId = null;
            SelectedCrime = existing;
            return;
        }

        pendingCrimeId = crimeId;
    }

    private void ResolveCrimeSelection()
    {
        string? requestedId = null;
        if (!string.IsNullOrWhiteSpace(pendingCrimeId) &&
            crimesById.ContainsKey(pendingCrimeId))
        {
            requestedId = pendingCrimeId;
            pendingCrimeId = null;
        }
        else if ((currentActivity ?? Session.Current.Activity)?.Target is ActivityTarget.Crime crime &&
                 crimesById.ContainsKey(crime.CrimeId))
        {
            requestedId = crime.CrimeId;
        }
        else if (SelectedCrime is not null && crimesById.ContainsKey(SelectedCrime.Id))
        {
            requestedId = SelectedCrime.Id;
        }

        var row = requestedId is not null
            ? Crimes.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, requestedId, StringComparison.OrdinalIgnoreCase))
            : Crimes.FirstOrDefault();
        if (!ReferenceEquals(SelectedCrime, row))
        {
            SelectedCrime = row;
            return;
        }

        foreach (var crime in Crimes)
            crime.IsSelected = ReferenceEquals(crime, row);
    }

    private void ReconcileCrimes()
    {
        var existing = Crimes.ToDictionary(crime => crime.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = crimeCatalog.Select(crime => crime.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Crimes.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Crimes[index].Id))
            {
                existing.Remove(Crimes[index].Id);
                Crimes.RemoveAt(index);
            }
        }

        for (var index = 0; index < crimeCatalog.Count; index++)
        {
            var crime = crimeCatalog[index];
            if (!existing.TryGetValue(crime.Id, out var row))
            {
                row = new CrimeJobViewModel(crime.Id, crime.Name);
                existing[crime.Id] = row;
                Crimes.Insert(index, row);
            }
            else
            {
                row.Name = crime.Name;
                var currentIndex = Crimes.IndexOf(row);
                if (currentIndex != index)
                    Crimes.Move(currentIndex, index);
            }
        }
    }

    private void UpdateJobRows()
    {
        var runningCrimeId = (currentActivity?.Target as ActivityTarget.Crime)?.CrimeId;
        foreach (var row in Crimes)
        {
            if (!crimesById.TryGetValue(row.Id, out var crime))
                continue;

            var risk = CrimeAdvisor.RiskLabel(crime.SuccessChance);
            row.RiskText = risk;
            row.IsSelected = ReferenceEquals(row, SelectedCrime);
            row.IsRunning = runningCrimeId is not null &&
                string.Equals(runningCrimeId, row.Id, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void UpdateSkillViews(PlayerView player)
    {
        skillViews.Clear();
        if (player.Skills.IsDefaultOrEmpty)
            return;
        foreach (var skill in player.Skills)
            skillViews[skill.Id] = skill;
    }

    private void UpdateDossier()
    {
        CrimeQueryResult? selected = null;
        if (SelectedCrime is not null)
            crimesById.TryGetValue(SelectedCrime.Id, out selected);

        if (selected is null)
        {
            ClearDossier();
            UpdateWeakSpot(null);
            NotifyCrimeCommands();
            return;
        }

        Title = $"Dossier: {selected.Name}";
        SelectedCrimeName = selected.Name;
        SelectedCrimeDescription = selected.Description;
        RiskText = CrimeAdvisor.RiskLabel(selected.SuccessChance);
        SuccessChanceText = string.Create(
            CultureInfo.InvariantCulture,
            $"{selected.SuccessChance * 100d:0.#}%");
        PayoutText = string.Create(
            CultureInfo.InvariantCulture,
            $"${selected.MoneyReward:0.##}");
        DurationText = string.Create(
            CultureInfo.InvariantCulture,
            $"{selected.Duration.TotalSeconds:0.##} s");
        AveragePayoutText = string.Create(
            CultureInfo.InvariantCulture,
            $"${CrimeAdvisor.AveragePayoutPerSecond(selected):0.##}/s");
        SuccessXpText = FormatExperience(selected.SuccessExperience);
        FailureXpText = FormatExperience(selected.FailureExperience);

        ReconcileOdds(selected);

        var running = currentActivity?.Target is ActivityTarget.Crime crime &&
            string.Equals(crime.CrimeId, selected.Id, StringComparison.OrdinalIgnoreCase);
        IsSelectedCrimeRunning = running;
        ActionLabel = running ? "Abort job" : "Start job";

        if (running && currentActivity is not null)
        {
            var durationTicks = selected.Duration.Ticks;
            var withinTicks = durationTicks > 0
                ? currentActivity.Elapsed.Ticks % durationTicks
                : 0L;
            AttemptProgress = durationTicks > 0
                ? (double)withinTicks / durationTicks
                : 0d;
            AttemptText = string.Create(
                CultureInfo.InvariantCulture,
                $"Attempt {currentActivity.Attempts + 1}, {TimeSpan.FromTicks(withinTicks).TotalSeconds:0.0} s of {selected.Duration.TotalSeconds:0.#} s");
            var successLabel = currentActivity.Successes == 1 ? "success" : "successes";
            ActualEarnedText = string.Create(
                CultureInfo.InvariantCulture,
                $"Actual earned: ${currentActivity.MoneyEarned:0.##} · {currentActivity.Successes} {successLabel}");
            ShowAttemptBar = true;
            ShowActualEarned = true;
        }
        else
        {
            ShowAttemptBar = false;
            AttemptProgress = 0d;
            AttemptText = string.Empty;
            ShowActualEarned = false;
            ActualEarnedText = string.Empty;
        }

        UpdateWeakSpot(selected);
        NotifyCrimeCommands();
    }

    private void ClearDossier()
    {
        Title = "Dossier";
        SelectedCrimeName = string.Empty;
        SelectedCrimeDescription = string.Empty;
        RiskText = string.Empty;
        PayoutText = string.Empty;
        SuccessChanceText = string.Empty;
        DurationText = string.Empty;
        AveragePayoutText = string.Empty;
        SuccessXpText = string.Empty;
        FailureXpText = string.Empty;
        ActualEarnedText = string.Empty;
        ShowActualEarned = false;
        ShowAttemptBar = false;
        AttemptProgress = 0d;
        AttemptText = string.Empty;
        ActionLabel = "Start job";
        IsSelectedCrimeRunning = false;
        Odds.Clear();
    }

    private void ReconcileOdds(CrimeQueryResult crime)
    {
        var entries = crime.SuccessWeights
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => CrimeAdvisor.SkillOrder(pair.Key))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .ToArray();
        var desiredIds = entries
            .Select(pair => pair.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existing = Odds.ToDictionary(row => row.SkillId, StringComparer.OrdinalIgnoreCase);
        for (var index = Odds.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Odds[index].SkillId))
            {
                existing.Remove(Odds[index].SkillId);
                Odds.RemoveAt(index);
            }
        }

        for (var index = 0; index < entries.Length; index++)
        {
            var (skillId, _) = entries[index];
            if (!existing.TryGetValue(skillId, out var row))
            {
                row = new CrimeOddsViewModel(skillId);
                existing[skillId] = row;
                Odds.Insert(index, row);
            }
            else
            {
                var currentIndex = Odds.IndexOf(row);
                if (currentIndex != index)
                    Odds.Move(currentIndex, index);
            }

            row.LevelText = skillViews.TryGetValue(skillId, out var skill)
                ? string.Create(CultureInfo.InvariantCulture, $"level {skill.Level}")
                : "level —";
            var share = CrimeAdvisor.WeightShare(crime, skillId);
            row.WeightShare = share;
            row.WeightShareText = string.Create(CultureInfo.InvariantCulture, $"{share * 100d:0.#}%");
        }
    }

    private void UpdateWeakSpot(CrimeQueryResult? crime)
    {
        weakSpotSkillId = null;
        shortcutKind = ShortcutKind.None;
        if (crime is null || !hasLearnUnlock)
        {
            HasWeakSpot = false;
            WeakSpotText = string.Empty;
            WeakSpotDetail = string.Empty;
            WeakSpotActionLabel = string.Empty;
            UseWeakSpotCommand.NotifyCanExecuteChanged();
            return;
        }

        var weakSpot = CrimeAdvisor.FindWeakSpot(crime, skillViews);
        if (weakSpot is null)
        {
            HasWeakSpot = false;
            WeakSpotText = string.Empty;
            WeakSpotDetail = string.Empty;
            WeakSpotActionLabel = string.Empty;
            UseWeakSpotCommand.NotifyCanExecuteChanged();
            return;
        }

        if (trainingSkills.Contains(weakSpot.SkillId))
            shortcutKind = ShortcutKind.Training;
        else if (studySkills.Contains(weakSpot.SkillId))
            shortcutKind = ShortcutKind.Study;
        else
        {
            HasWeakSpot = false;
            WeakSpotText = string.Empty;
            WeakSpotDetail = string.Empty;
            WeakSpotActionLabel = string.Empty;
            UseWeakSpotCommand.NotifyCanExecuteChanged();
            return;
        }

        weakSpotSkillId = weakSpot.SkillId;
        var skillName = SkillIds.GetDisplayName(weakSpot.SkillId);
        var share = CrimeAdvisor.WeightShare(crime, weakSpot.SkillId);
        var actionVerb = shortcutKind == ShortcutKind.Training ? "Training" : "Studying";
        HasWeakSpot = true;
        WeakSpotText = string.Create(
            CultureInfo.InvariantCulture,
            $"Weak spot: {skillName} counts for {share * 100d:0}% and is your best odds per XP. {actionVerb} it would raise your odds.");
        WeakSpotDetail = string.Create(
            CultureInfo.InvariantCulture,
            $"{skillName} · {weakSpot.RemainingExperience:0.#} XP to next level · {share * 100d:0.#}% weight share");
        WeakSpotActionLabel = shortcutKind == ShortcutKind.Training
            ? $"Train {skillName}"
            : $"Study {skillName}";
        UseWeakSpotCommand.NotifyCanExecuteChanged();
    }

    private void NotifyCrimeCommands()
    {
        ToggleCrimeCommand.NotifyCanExecuteChanged();
        UseWeakSpotCommand.NotifyCanExecuteChanged();
    }

    private void UpdateStatus()
    {
        if (!hasCatalog)
        {
            SetContextStatus(string.Empty);
            return;
        }

        var activity = currentActivity;
        if (activity?.Target is ActivityTarget.Crime running)
        {
            if (crimesById.ContainsKey(running.CrimeId) &&
                SelectedCrime is not null &&
                string.Equals(SelectedCrime.Id, running.CrimeId, StringComparison.OrdinalIgnoreCase))
            {
                var successLabel = activity.Successes == 1 ? "success" : "successes";
                SetContextStatus(string.Create(
                    CultureInfo.InvariantCulture,
                    $"Job running, repeats until stopped. Rewards: {SuccessXpText} per success, {FailureXpText} on failure (Focused estimates). Actual earned: ${activity.MoneyEarned:0.##} · {activity.Successes} {successLabel}."));
                return;
            }

            SetContextStatus($"Another activity is running: {ActivityDisplay.Label(activity)}.");
            return;
        }

        if (activity is not null)
        {
            SetContextStatus($"Another activity is running: {ActivityDisplay.Label(activity)}.");
            return;
        }

        if (SelectedCrime is null || !crimesById.TryGetValue(SelectedCrime.Id, out var selected))
        {
            SetContextStatus(string.Empty);
            return;
        }

        SetContextStatus(string.Create(
            CultureInfo.InvariantCulture,
            $"{selected.Name}: {selected.SuccessChance * 100d:0.#}% chance (Focused estimate), ${selected.MoneyReward:0.##} payout, {selected.Duration.TotalSeconds:0.##} s. Rewards: {SuccessXpText} per success, {FailureXpText} on failure. Press start to run the job."));
    }

    private static string FormatExperience(ImmutableDictionary<string, double> experience)
    {
        if (experience is null || experience.IsEmpty)
            return "—";

        var entries = experience
            .OrderBy(pair => CrimeAdvisor.SkillOrder(pair.Key))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => string.Create(
                CultureInfo.InvariantCulture,
                $"{pair.Value:0.##} {SkillIds.GetDisplayName(pair.Key)}"))
            .ToArray();
        return entries.Length == 0 ? "—" : string.Join(", ", entries);
    }

    private static bool HasLearnUnlock(GameView view) =>
        view.Unlocks.Unlocked.Any(unlock =>
            string.Equals(unlock, UnlockIds.ActivitiesLearn, StringComparison.Ordinal));

    private static bool TryGetTrainingCourseSkill(CourseQueryResult course, out string skillId)
    {
        skillId = string.Empty;
        if (course.Offers.IsDefaultOrEmpty)
            return false;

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

    partial void OnSelectedCrimeChanged(CrimeJobViewModel? value)
    {
        foreach (var crime in Crimes)
            crime.IsSelected = ReferenceEquals(crime, value);

        UpdateDossier();
        UpdateStatus();
    }

    private enum ShortcutKind
    {
        None,
        Training,
        Study
    }
}
