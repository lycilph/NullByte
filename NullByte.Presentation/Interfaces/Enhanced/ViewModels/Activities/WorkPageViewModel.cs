using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Companies;
using NullByte.Core.Gameplay.Skills;
using NullByte.Core.Views;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Infrastructure;
using System.Collections.ObjectModel;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class WorkPageViewModel : ActivityPageViewModel
{
    private readonly Dictionary<string, CompanyQueryResult> companiesById = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SkillView> skillViews = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<CompanyQueryResult> companyCatalog = [];
    private ActivityView? currentActivity;
    private ActivityTarget? lastWorkTarget;
    private string? pendingCompanyId;
    private string? pendingCareerId;
    private bool hasCatalog;
    private bool suppressSelectionSync;

    public WorkPageViewModel(
        IGameSession session,
        ActivityPresenter activity,
        IDispatcher dispatcher)
        : base(session, activity, dispatcher)
    {
        Title = "Career ladder";
    }

    public ObservableCollection<WorkCompanyViewModel> Companies { get; } = [];

    public ObservableCollection<WorkCareerViewModel> Careers { get; } = [];

    public ObservableCollection<WorkRankViewModel> Ranks { get; } = [];

    public ObservableCollection<PromotionRequirementViewModel> PromotionRequirements { get; } = [];

    [ObservableProperty]
    public partial WorkCompanyViewModel? SelectedCompany { get; set; }

    [ObservableProperty]
    public partial WorkCareerViewModel? SelectedCareer { get; set; }

    [ObservableProperty]
    public partial bool HasSelection { get; set; }

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    [ObservableProperty]
    public partial string CompanyName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CompanyDescription { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowCompanyDescription { get; set; }

    [ObservableProperty]
    public partial string CompanyMonogram { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string EmploymentStatusText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RoleText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeReputationText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string BadgeAutomationName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string CareerNote { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasCareerNote { get; set; }

    [ObservableProperty]
    public partial string LedgerKicker { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SalaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ReputationRateText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SkillRatesText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string WeightsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowShiftLedger { get; set; }

    [ObservableProperty]
    public partial string ShiftHeadingText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ShiftModeText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ShiftEarnedText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ShiftReputationText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ShiftXpText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string PromotionTitle { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasPromotionBlock { get; set; }

    [ObservableProperty]
    public partial string PromotionNote { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool HasPromotionNote { get; set; }

    [ObservableProperty]
    public partial string ActionLabel { get; set; } = "Apply";

    [ObservableProperty]
    public partial bool IsClockedIn { get; set; }

    protected override void OnActivated()
    {
        lastWorkTarget = null;
        if (Session.Current.Activity?.Target is ActivityTarget.CompanyWork work)
            RequestCompanySelection(work.CompanyId, work.CareerId);
    }

    protected override void OnRuntimeReplaced()
    {
        hasCatalog = false;
        currentActivity = null;
        lastWorkTarget = null;
        pendingCompanyId = null;
        pendingCareerId = null;
        companiesById.Clear();
        skillViews.Clear();
        companyCatalog = [];
        suppressSelectionSync = true;
        Companies.Clear();
        Careers.Clear();
        Ranks.Clear();
        PromotionRequirements.Clear();
        SelectedCompany = null;
        SelectedCareer = null;
        suppressSelectionSync = false;
        ClearPresentation();
        Title = "Career ladder";
        SetContextStatus(string.Empty);
    }

    protected override bool BelongsToPage(ActivityTarget target) => target is ActivityTarget.CompanyWork;

    protected override void OnGameEvent(GameEvent gameEvent)
    {
        if (gameEvent is CompanyHired or CompanyPromoted)
            RequestReload();
    }

    protected override void OnSharedActivityChanged(string? propertyName)
    {
        if (propertyName is nameof(ActivityPresenter.IsBusy)
            or nameof(ActivityPresenter.HasActivity)
            or nameof(ActivityPresenter.Target)
            or nameof(ActivityPresenter.IsBlocking))
        {
            UpdateAll();
        }
    }

    protected override void OnBusyChanged() => UpdateAll();

    protected override void ApplyCatalog(ActivityCatalogQueryResult catalog)
    {
        companyCatalog = catalog.Companies;
        companiesById.Clear();
        foreach (var company in companyCatalog)
            companiesById[company.Id] = company;

        ReconcileCompanies();
        hasCatalog = true;

        var target = (currentActivity ?? Session.Current.Activity)?.Target as ActivityTarget.CompanyWork;
        var preferredCompanyId = pendingCompanyId;
        if (preferredCompanyId is null && target is not null && companiesById.ContainsKey(target.CompanyId))
            preferredCompanyId = target.CompanyId;
        if (preferredCompanyId is null && SelectedCompany is not null && companiesById.ContainsKey(SelectedCompany.Id))
            preferredCompanyId = SelectedCompany.Id;

        var companyRow = preferredCompanyId is not null
            ? Companies.FirstOrDefault(company =>
                string.Equals(company.Id, preferredCompanyId, StringComparison.OrdinalIgnoreCase))
            : Companies.FirstOrDefault();

        string? preferredCareerId = pendingCareerId;
        if (preferredCareerId is null && target is not null && companyRow is not null &&
            string.Equals(target.CompanyId, companyRow.Id, StringComparison.OrdinalIgnoreCase))
        {
            preferredCareerId = target.CareerId;
        }
        if (preferredCareerId is null && SelectedCareer is not null)
            preferredCareerId = SelectedCareer.Id;

        pendingCompanyId = null;
        pendingCareerId = null;
        suppressSelectionSync = true;
        SelectedCompany = companyRow;
        suppressSelectionSync = false;
        SyncCareers(companyRow, preferredCareerId);
        UpdateAll();
    }

    protected override void ApplyView(GameView view)
    {
        currentActivity = view.Activity;
        UpdateSkillViews(view.Player);

        var target = view.Activity?.Target;
        if (target is ActivityTarget.CompanyWork work && !Equals(work, lastWorkTarget))
            RequestCompanySelection(work.CompanyId, work.CareerId);
        lastWorkTarget = target;
        UpdateAll();
    }

    [RelayCommand]
    private void SelectCompany(WorkCompanyViewModel? company)
    {
        if (company is null || ReferenceEquals(company, SelectedCompany))
            return;
        pendingCareerId = null;
        SelectedCompany = company;
    }

    [RelayCommand]
    private void SelectCareer(WorkCareerViewModel? career)
    {
        if (career is null || ReferenceEquals(career, SelectedCareer))
            return;

        pendingCareerId = null;
        SelectedCareer = career;
    }

    [RelayCommand(CanExecute = nameof(CanToggleWork))]
    private async Task ToggleWorkAsync()
    {
        if (!CanToggleWork() || SelectedCompany is null || SelectedCareer is null)
            return;

        var company = GetSelectedCompany();
        var career = GetSelectedCareer();
        if (company is null || career is null)
            return;

        if (IsRunningSelected(company, career))
        {
            await Activity.StopCommand.ExecuteAsync(null);
            return;
        }

        if (Activity.HasActivity || IsInteractionBusy)
            return;

        if (company.IsEmployed)
        {
            await StartAsync(
                new StartCompanyWorkCommand(company.Id, career.Id, ActivityMode.Focused),
                failureFallback: "Unable to start work.");
            return;
        }

        await StartAsync(
            new ApplyForCompanyCommand(company.Id, career.Id),
            failureFallback: "Unable to apply for the job.");
    }

    private bool CanToggleWork()
    {
        if (!IsActive || IsInteractionBusy || SelectedCompany is null || SelectedCareer is null)
            return false;

        var company = GetSelectedCompany();
        var career = GetSelectedCareer();
        if (company is null || career is null)
            return false;

        if (IsRunningSelected(company, career))
            return true;
        if (Activity.HasActivity)
            return false;

        if (company.IsEmployed)
            return string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase);

        return WorkAdvisor.FindEntryRankIndex(career, company.Reputation, skillViews) >= 0;
    }

    private void RequestCompanySelection(string companyId, string? careerId)
    {
        if (string.IsNullOrWhiteSpace(companyId))
            return;

        if (!hasCatalog)
        {
            pendingCompanyId = companyId;
            pendingCareerId = careerId;
            return;
        }

        var row = Companies.FirstOrDefault(company =>
            string.Equals(company.Id, companyId, StringComparison.OrdinalIgnoreCase));
        if (row is null)
        {
            pendingCompanyId = companyId;
            pendingCareerId = careerId;
            return;
        }

        pendingCompanyId = null;
        if (!ReferenceEquals(SelectedCompany, row))
        {
            pendingCareerId = careerId;
            SelectedCompany = row;
            return;
        }

        if (!string.IsNullOrWhiteSpace(careerId))
        {
            var careerRow = Careers.FirstOrDefault(career =>
                string.Equals(career.Id, careerId, StringComparison.OrdinalIgnoreCase));
            if (careerRow is not null)
            {
                SelectedCareer = careerRow;
                return;
            }

            SyncCareers(row, careerId);
            UpdateAll();
        }
    }

    private void ReconcileCompanies()
    {
        var existing = Companies.ToDictionary(company => company.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = companyCatalog.Select(company => company.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Companies.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Companies[index].Id))
            {
                existing.Remove(Companies[index].Id);
                Companies.RemoveAt(index);
            }
        }

        for (var index = 0; index < companyCatalog.Count; index++)
        {
            var company = companyCatalog[index];
            if (!existing.TryGetValue(company.Id, out var row))
            {
                row = new WorkCompanyViewModel(company.Id, company.Name);
                existing[company.Id] = row;
                Companies.Insert(index, row);
            }
            else
            {
                row.Name = company.Name;
                var currentIndex = Companies.IndexOf(row);
                if (currentIndex != index)
                    Companies.Move(currentIndex, index);
            }
        }
    }

    private void SyncCareers(WorkCompanyViewModel? company, string? preferredCareerId)
    {
        var queryCompany = company is null ? null : companiesById.GetValueOrDefault(company.Id);
        var desired = queryCompany?.Careers
            .Select(career => (Id: career.Id, Name: career.Name))
            .ToArray() ?? [];

        var existing = Careers.ToDictionary(career => career.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = desired.Select(career => career.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Careers.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Careers[index].Id))
            {
                existing.Remove(Careers[index].Id);
                Careers.RemoveAt(index);
            }
        }

        for (var index = 0; index < desired.Length; index++)
        {
            var entry = desired[index];
            if (!existing.TryGetValue(entry.Id, out var row))
            {
                row = new WorkCareerViewModel(entry.Id, entry.Name);
                existing[entry.Id] = row;
                Careers.Insert(index, row);
            }
            else
            {
                row.Name = entry.Name;
                var currentIndex = Careers.IndexOf(row);
                if (currentIndex != index)
                    Careers.Move(currentIndex, index);
            }
        }

        var previousId = SelectedCareer?.Id;
        var targetId = !string.IsNullOrWhiteSpace(preferredCareerId) && desiredIds.Contains(preferredCareerId)
            ? preferredCareerId
            : previousId is not null && desiredIds.Contains(previousId)
                ? previousId
                : Careers.FirstOrDefault()?.Id;
        var target = targetId is null
            ? null
            : Careers.FirstOrDefault(career =>
                string.Equals(career.Id, targetId, StringComparison.OrdinalIgnoreCase));

        suppressSelectionSync = true;
        SelectedCareer = target;
        suppressSelectionSync = false;
        foreach (var career in Careers)
            career.IsSelected = ReferenceEquals(career, target);
    }

    private void UpdateAll()
    {
        if (!hasCatalog)
            return;

        var company = GetSelectedCompany();
        var career = GetSelectedCareer();
        HasSelection = company is not null && career is not null;
        IsEmpty = companyCatalog.Count == 0;
        UpdateCompanyRows(company, career);
        UpdateCareerRows();
        if (company is null || career is null)
        {
            ClearPresentation();
            UpdateAction(null, null);
            SetContextStatus(string.Empty);
            return;
        }

        Title = $"Career ladder: {company.Name}";
        UpdateBadge(company, career);
        UpdateLedger(company, career);
        UpdateLadderAndPromotion(company, career);
        UpdateShiftLedger(company, career);
        UpdateAction(company, career);
        UpdateStatus(company, career);
    }

    private void UpdateCompanyRows(CompanyQueryResult? selectedCompany, CompanyCareerQueryResult? selectedCareer)
    {
        var running = currentActivity?.Target as ActivityTarget.CompanyWork;
        foreach (var row in Companies)
        {
            if (!companiesById.TryGetValue(row.Id, out var company))
                continue;

            row.Name = company.Name;
            row.IsSelected = ReferenceEquals(row, SelectedCompany);
            if (running is not null &&
                string.Equals(running.CompanyId, row.Id, StringComparison.OrdinalIgnoreCase))
            {
                row.IsOnShift = true;
                var runningCareer = company.Careers.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, running.CareerId, StringComparison.OrdinalIgnoreCase));
                var runningRank = runningCareer?.Ranks.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, running.RankId, StringComparison.OrdinalIgnoreCase));
                row.DetailText = "On shift · " + (runningRank?.Name ?? running.RankId);
            }
            else if (company.IsEmployed)
            {
                row.IsOnShift = false;
                row.DetailText = "Employed · " + FindCurrentRankName(company);
            }
            else
            {
                row.IsOnShift = false;
                row.DetailText = "Not employed";
            }
        }
    }

    private void UpdateCareerRows()
    {
        foreach (var career in Careers)
            career.IsSelected = ReferenceEquals(career, SelectedCareer);
    }

    private void UpdateBadge(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        var runningSelected = IsRunningSelected(company, career);
        EmploymentStatusText = runningSelected
            ? "ON SHIFT"
            : company.IsEmployed
                ? "EMPLOYED"
                : "NOT EMPLOYED";
        CompanyName = company.Name;
        CompanyDescription = company.Description;
        ShowCompanyDescription = !string.IsNullOrWhiteSpace(company.Description);
        CompanyMonogram = WorkAdvisor.Monogram(company.Name);

        string role;
        string currentCareerName;
        if (company.IsEmployed)
        {
            var employedCareer = company.Careers.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, company.CurrentCareerId, StringComparison.OrdinalIgnoreCase));
            currentCareerName = employedCareer?.Name ?? company.CurrentCareerId;
            var currentRank = employedCareer?.Ranks.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, company.CurrentRankId, StringComparison.OrdinalIgnoreCase));
            role = $"{currentCareerName} · {currentRank?.Name ?? company.CurrentRankId}";
        }
        else
        {
            currentCareerName = string.Empty;
            role = "No current position";
        }

        RoleText = role;
        BadgeReputationText = string.Create(
            CultureInfo.InvariantCulture,
            $"Company reputation {company.Reputation:0.##}");
        BadgeAutomationName = string.Create(
            CultureInfo.InvariantCulture,
            $"{company.Name}, {EmploymentStatusText.ToLowerInvariant()}, {role}, company reputation {company.Reputation:0.##}");

        if (company.IsEmployed &&
            !string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase))
        {
            CareerNote = $"Employed in {currentCareerName}";
            HasCareerNote = true;
        }
        else
        {
            CareerNote = string.Empty;
            HasCareerNote = false;
        }
    }

    private void UpdateLedger(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        var employedInThisCareer = company.IsEmployed &&
            string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase);
        CompanyRankQueryResult rank;
        string kicker;
        if (employedInThisCareer)
        {
            var currentIndex = WorkAdvisor.FindCurrentRankIndex(company, career);
            if (currentIndex < 0)
                currentIndex = FindRankIndex(career, company.CurrentRankId);
            rank = currentIndex >= 0 ? career.Ranks[currentIndex] : career.Ranks.FirstOrDefault()!;
            if (rank is null)
            {
                LedgerKicker = string.Empty;
                SalaryText = ReputationRateText = SkillRatesText = WeightsText = "—";
                return;
            }

            kicker = "COMPENSATION · FOCUSED ESTIMATES";
        }
        else if (company.IsEmployed)
        {
            rank = career.Ranks.FirstOrDefault()!;
            if (rank is null)
            {
                LedgerKicker = string.Empty;
                SalaryText = ReputationRateText = SkillRatesText = WeightsText = "—";
                return;
            }

            kicker = $"CAREER PREVIEW · {rank.Name.ToUpperInvariant()} · FOCUSED ESTIMATES";
        }
        else
        {
            var entryIndex = WorkAdvisor.FindEntryRankIndex(career, company.Reputation, skillViews);
            rank = entryIndex >= 0 ? career.Ranks[entryIndex] : career.Ranks.FirstOrDefault()!;
            if (rank is null)
            {
                LedgerKicker = string.Empty;
                SalaryText = ReputationRateText = SkillRatesText = WeightsText = "—";
                return;
            }

            kicker = entryIndex >= 0
                ? $"OFFER PREVIEW · {rank.Name.ToUpperInvariant()} · FOCUSED ESTIMATES"
                : $"NO QUALIFIED ENTRY · {rank.Name.ToUpperInvariant()} · FOCUSED ESTIMATES";
        }

        LedgerKicker = kicker;
        SalaryText = WorkAdvisor.FormatSalaryRate(rank.FocusedSalaryPerSecond);
        ReputationRateText = WorkAdvisor.FormatReputationRate(rank.FocusedReputationPerSecond);
        SkillRatesText = WorkAdvisor.FormatSkillRates(rank.ExperiencePerSecond);
        WeightsText = WorkAdvisor.FormatWeights(rank.ReputationWeights);
    }

    private void UpdateLadderAndPromotion(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        var employedInThisCareer = company.IsEmployed &&
            string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase);
        var currentIndex = employedInThisCareer ? WorkAdvisor.FindCurrentRankIndex(company, career) : -1;
        if (employedInThisCareer && currentIndex < 0)
            currentIndex = FindRankIndex(career, company.CurrentRankId);
        var entryIndex = !company.IsEmployed
            ? WorkAdvisor.FindEntryRankIndex(career, company.Reputation, skillViews)
            : -1;

        ReconcileRanks(career, employedInThisCareer, currentIndex, entryIndex);

        if (employedInThisCareer && currentIndex >= 0)
        {
            var next = currentIndex + 1 < career.Ranks.Length ? career.Ranks[currentIndex + 1] : null;
            if (next is null)
            {
                PromotionTitle = string.Empty;
                ReconcileRequirements([]);
                PromotionNote = "Top of the ladder — no further promotion.";
                HasPromotionNote = true;
            }
            else
            {
                PromotionTitle = $"NEXT · {next.Name.ToUpperInvariant()}";
                var requirements = WorkAdvisor.NextPromotionRequirements(company, career, currentIndex, skillViews);
                ReconcileRequirements(requirements);
                if (requirements.Count == 0 || requirements.All(requirement => requirement.IsMet))
                {
                    PromotionNote = "Requirements met — clock in to promote.";
                    HasPromotionNote = true;
                }
                else
                {
                    PromotionNote = string.Empty;
                    HasPromotionNote = false;
                }
            }
        }
        else
        {
            PromotionTitle = string.Empty;
            ReconcileRequirements([]);
            PromotionNote = string.Empty;
            HasPromotionNote = false;
        }

        HasPromotionBlock = PromotionTitle.Length > 0 && PromotionRequirements.Count > 0;
    }

    private void ReconcileRanks(
        CompanyCareerQueryResult career,
        bool employedInThisCareer,
        int currentIndex,
        int entryIndex)
    {
        var existing = Ranks.ToDictionary(rank => rank.Id, StringComparer.OrdinalIgnoreCase);
        var desiredIds = career.Ranks.Select(rank => rank.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = Ranks.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(Ranks[index].Id))
            {
                existing.Remove(Ranks[index].Id);
                Ranks.RemoveAt(index);
            }
        }

        for (var index = 0; index < career.Ranks.Length; index++)
        {
            var rank = career.Ranks[index];
            if (!existing.TryGetValue(rank.Id, out var row))
            {
                row = new WorkRankViewModel(rank.Id);
                existing[rank.Id] = row;
                Ranks.Insert(index, row);
            }
            else
            {
                var currentRowIndex = Ranks.IndexOf(row);
                if (currentRowIndex != index)
                    Ranks.Move(currentRowIndex, index);
            }

            var state = "UPCOMING";
            if (employedInThisCareer)
            {
                if (index < currentIndex)
                    state = "PASSED";
                else if (index == currentIndex)
                    state = "CURRENT";
                else if (index == currentIndex + 1)
                    state = "NEXT";
            }
            else if (entryIndex >= 0 && index == entryIndex)
            {
                state = "ENTRY";
            }

            row.Number = index + 1;
            row.Name = rank.Name;
            row.SalaryText = WorkAdvisor.FormatSalaryRate(rank.FocusedSalaryPerSecond);
            row.RequirementsText = rank.RequirementsText;
            row.StatusText = state;
            row.IsPassed = state == "PASSED";
            row.IsCurrent = state == "CURRENT";
            row.IsNext = state == "NEXT";
            row.IsEntry = state == "ENTRY";
            row.IsUpcoming = state == "UPCOMING";
            row.ShowRequirements = !(employedInThisCareer &&
                (index == currentIndex || index == currentIndex + 1));
            row.AutomationName = $"Rank {index + 1}, {rank.Name}, {state.ToLowerInvariant()}, {row.SalaryText}, {rank.RequirementsText}";
        }
    }

    private void ReconcileRequirements(IReadOnlyList<WorkRequirement> requirements)
    {
        var existing = PromotionRequirements.ToDictionary(row => row.Key, StringComparer.OrdinalIgnoreCase);
        var desiredKeys = requirements.Select(requirement => requirement.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var index = PromotionRequirements.Count - 1; index >= 0; index--)
        {
            if (!desiredKeys.Contains(PromotionRequirements[index].Key))
            {
                existing.Remove(PromotionRequirements[index].Key);
                PromotionRequirements.RemoveAt(index);
            }
        }

        for (var index = 0; index < requirements.Count; index++)
        {
            var requirement = requirements[index];
            if (!existing.TryGetValue(requirement.Key, out var row))
            {
                row = new PromotionRequirementViewModel(requirement.Key);
                existing[requirement.Key] = row;
                PromotionRequirements.Insert(index, row);
            }
            else
            {
                var currentRowIndex = PromotionRequirements.IndexOf(row);
                if (currentRowIndex != index)
                    PromotionRequirements.Move(currentRowIndex, index);
            }

            row.Label = requirement.Label;
            row.ValueText = requirement.ValueText;
            row.Progress = requirement.Progress;
            row.IsMet = requirement.IsMet;
            row.AutomationName = requirement.AutomationName;
        }
    }

    private void UpdateShiftLedger(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        var activity = currentActivity;
        if (activity?.Target is ActivityTarget.CompanyWork running &&
            string.Equals(running.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(running.CareerId, career.Id, StringComparison.OrdinalIgnoreCase))
        {
            ShowShiftLedger = true;
            ShiftHeadingText = $"● ON SHIFT · {ActivityDisplay.Elapsed(activity.Elapsed)}";
            ShiftModeText = ActivityDisplay.ModeLabel(activity.Mode).ToUpperInvariant();
            ShiftEarnedText = string.Create(
                CultureInfo.InvariantCulture,
                $"${activity.MoneyEarned:N2}");
            ShiftReputationText = string.Create(
                CultureInfo.InvariantCulture,
                $"+{activity.CompanyReputationGained:0.##}");
            ShiftXpText = ActivityDisplay.FormatExperience(activity.ExperienceGained);
            return;
        }

        ShowShiftLedger = false;
        ShiftHeadingText = string.Empty;
        ShiftModeText = string.Empty;
        ShiftEarnedText = string.Empty;
        ShiftReputationText = string.Empty;
        ShiftXpText = string.Empty;
    }

    private void UpdateAction(CompanyQueryResult? company, CompanyCareerQueryResult? career)
    {
        if (company is null || career is null)
        {
            IsClockedIn = false;
            ActionLabel = "Apply";
            ToggleWorkCommand.NotifyCanExecuteChanged();
            return;
        }

        var runningSelected = IsRunningSelected(company, career);
        IsClockedIn = runningSelected;
        if (runningSelected)
        {
            ActionLabel = "Clock out";
        }
        else if (company.IsEmployed)
        {
            ActionLabel = string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase)
                ? "Clock in"
                : "Already employed";
        }
        else
        {
            ActionLabel = $"Apply for {career.Name}";
        }

        ToggleWorkCommand.NotifyCanExecuteChanged();
    }

    private void UpdateStatus(CompanyQueryResult company, CompanyCareerQueryResult career)
    {
        var activity = currentActivity;
        if (activity?.Target is ActivityTarget.CompanyWork running &&
            string.Equals(running.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(running.CareerId, career.Id, StringComparison.OrdinalIgnoreCase))
        {
            var rank = career.Ranks.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, running.RankId, StringComparison.OrdinalIgnoreCase));
            SetContextStatus(
                $"On shift at {company.Name} as {rank?.Name ?? running.RankId}. Actual rewards are in the shift ledger.");
            return;
        }

        if (activity is not null)
        {
            SetContextStatus($"Another activity is running: {ActivityDisplay.Label(activity)}.");
            return;
        }

        if (company.IsEmployed)
        {
            var currentCareer = company.Careers.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, company.CurrentCareerId, StringComparison.OrdinalIgnoreCase));
            if (currentCareer is not null &&
                !string.Equals(company.CurrentCareerId, career.Id, StringComparison.OrdinalIgnoreCase))
            {
                SetContextStatus($"You already work at {company.Name} in {currentCareer.Name}.");
                return;
            }

            var currentIndex = WorkAdvisor.FindCurrentRankIndex(company, career);
            if (currentIndex < 0)
                currentIndex = FindRankIndex(career, company.CurrentRankId);
            var rank = currentIndex >= 0 ? career.Ranks[currentIndex] : null;
            if (rank is null)
            {
                SetContextStatus($"Employed at {company.Name}.");
                return;
            }

            var next = currentIndex + 1 < career.Ranks.Length ? career.Ranks[currentIndex + 1] : null;
            SetContextStatus(next is null
                ? $"{rank.Name} in {career.Name} at {company.Name}. Top rank reached."
                : $"{rank.Name} in {career.Name} at {company.Name}. Next: {next.Name}.");
            return;
        }

        var entryIndex = WorkAdvisor.FindEntryRankIndex(career, company.Reputation, skillViews);
        if (entryIndex < 0)
        {
            SetContextStatus($"No qualified entry rank in {career.Name} at {company.Name}.");
            return;
        }

        var entry = career.Ranks[entryIndex];
        SetContextStatus($"{company.Name} · {career.Name}: apply as {entry.Name} (Focused offer preview).");
    }

    private void UpdateSkillViews(PlayerView player)
    {
        skillViews.Clear();
        if (player.Skills.IsDefaultOrEmpty)
            return;
        foreach (var skill in player.Skills)
            skillViews[skill.Id] = skill;
    }

    private bool IsRunningSelected(CompanyQueryResult company, CompanyCareerQueryResult career) =>
        currentActivity?.Target is ActivityTarget.CompanyWork running &&
        string.Equals(running.CompanyId, company.Id, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(running.CareerId, career.Id, StringComparison.OrdinalIgnoreCase);

    private CompanyQueryResult? GetSelectedCompany() =>
        SelectedCompany is not null && companiesById.TryGetValue(SelectedCompany.Id, out var company)
            ? company
            : null;

    private CompanyCareerQueryResult? GetSelectedCareer()
    {
        var company = GetSelectedCompany();
        if (company is null || SelectedCareer is null)
            return null;
        return company.Careers.FirstOrDefault(career =>
            string.Equals(career.Id, SelectedCareer.Id, StringComparison.OrdinalIgnoreCase));
    }

    private static int FindRankIndex(CompanyCareerQueryResult career, string? rankId)
    {
        if (string.IsNullOrWhiteSpace(rankId))
            return -1;
        for (var index = 0; index < career.Ranks.Length; index++)
        {
            if (string.Equals(career.Ranks[index].Id, rankId, StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return -1;
    }

    private static string FindCurrentRankName(CompanyQueryResult company)
    {
        foreach (var career in company.Careers)
        {
            var rank = career.Ranks.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, company.CurrentRankId, StringComparison.OrdinalIgnoreCase));
            if (rank is not null)
                return rank.Name;
        }

        return string.IsNullOrWhiteSpace(company.CurrentRankId) ? "Employed" : company.CurrentRankId;
    }

    private void ClearPresentation()
    {
        CompanyName = string.Empty;
        CompanyDescription = string.Empty;
        ShowCompanyDescription = false;
        CompanyMonogram = string.Empty;
        EmploymentStatusText = string.Empty;
        RoleText = string.Empty;
        BadgeReputationText = string.Empty;
        BadgeAutomationName = string.Empty;
        CareerNote = string.Empty;
        HasCareerNote = false;
        LedgerKicker = string.Empty;
        SalaryText = string.Empty;
        ReputationRateText = string.Empty;
        SkillRatesText = string.Empty;
        WeightsText = string.Empty;
        PromotionTitle = string.Empty;
        HasPromotionBlock = false;
        PromotionNote = string.Empty;
        HasPromotionNote = false;
        Ranks.Clear();
        PromotionRequirements.Clear();
        ShowShiftLedger = false;
        ShiftHeadingText = string.Empty;
        ShiftModeText = string.Empty;
        ShiftEarnedText = string.Empty;
        ShiftReputationText = string.Empty;
        ShiftXpText = string.Empty;
        IsClockedIn = false;
        ActionLabel = "Apply";
        HasSelection = false;
        IsEmpty = hasCatalog && companyCatalog.Count == 0;
        UpdateCompanyRows(null, null);
        UpdateCareerRows();
    }

    partial void OnSelectedCompanyChanged(WorkCompanyViewModel? value)
    {
        foreach (var company in Companies)
            company.IsSelected = ReferenceEquals(company, value);

        if (suppressSelectionSync || !hasCatalog)
            return;

        var preferredCareerId = pendingCareerId ?? SelectedCareer?.Id;
        pendingCareerId = null;
        SyncCareers(value, preferredCareerId);
        UpdateAll();
    }

    partial void OnSelectedCareerChanged(WorkCareerViewModel? value)
    {
        foreach (var career in Careers)
            career.IsSelected = ReferenceEquals(career, value);

        if (!suppressSelectionSync && hasCatalog)
            UpdateAll();
    }
}
