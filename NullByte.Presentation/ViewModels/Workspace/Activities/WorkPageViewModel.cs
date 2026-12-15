using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.Presentation.ViewModels.Workspace.Activities;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace;

/// <summary>Work page: companies on the left, the rank the player can work at in each career on the right.</summary>
public sealed partial class WorkPageViewModel(IGameSession session) : ActivityPageViewModelBase(session)
{
    public ObservableCollection<WorkCompanyItemViewModel> Companies { get; } = [];

    [ObservableProperty] public partial WorkCompanyItemViewModel? SelectedCompany { get; set; }

    internal void Apply(IReadOnlyList<WorkCompanyView> companies)
    {
        CollectionSync.Update(
            Companies,
            companies,
            company => company.Id,
            item => item.Id,
            company => new WorkCompanyItemViewModel(company),
            (item, company) => item.Update(company));
        SelectedCompany = SelectedCompany is { } selected && Companies.Contains(selected)
            ? selected
            : Companies.FirstOrDefault();
    }

    /// <summary>Reputation grows every tick while working, so it comes from the live view rather than from a query.</summary>
    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);
        if (view.Activity is not { Kind: "Work", Reputation: { } reputation } activity) return;
        foreach (var company in Companies.Where(item => item.Id == activity.DefinitionId))
            company.UpdateReputation(reputation);
    }

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        await ApplyAsync(game, () => Apply(configuration.Work));
    }

    [RelayCommand]
    private Task StartAsync(WorkCareerItemViewModel? career) => career is null
        ? Task.CompletedTask
        : SubmitAsync(
            new StartActivityCommand(ActivityArea.Work, career.CompanyId, CareerId: career.CareerId),
            "The job could not be started.");
}

public sealed partial class WorkCompanyItemViewModel : ObservableObject
{
    public WorkCompanyItemViewModel(WorkCompanyView view)
    {
        Id = view.Id;
        Name = view.Name;
        Update(view);
    }

    public string Id { get; }
    public string Name { get; }
    public ObservableCollection<WorkCareerItemViewModel> Careers { get; } = [];

    [ObservableProperty] public partial string Summary { get; set; } = "";

    public void Update(WorkCompanyView view)
    {
        CollectionSync.Update(
            Careers,
            view.Careers,
            career => career.Id,
            item => item.CareerId,
            career => new WorkCareerItemViewModel(view.Id, view.Name, career),
            (item, career) => item.Update(career, view.Reputation));
        var employed = view.Careers.FirstOrDefault(career => career.IsEmployed);
        Summary = employed is null ? "Not employed" : employed.RankTitle;
    }

    public void UpdateReputation(double reputation)
    {
        foreach (var career in Careers) career.UpdateReputation(reputation);
    }
}

public sealed partial class WorkCareerItemViewModel : ObservableObject
{
    private double? nextRankReputation;

    public WorkCareerItemViewModel(string companyId, string companyName, WorkCareerView view)
    {
        CompanyId = companyId;
        CareerId = view.Id;
        CompanyName = companyName;
        CareerName = view.Name;
        Update(view, 0);
    }

    public string CompanyId { get; }
    public string CareerId { get; }
    public string CompanyName { get; }
    public string CareerName { get; }

    [ObservableProperty] public partial string RankTitle { get; set; } = "";
    [ObservableProperty] public partial string RankLabel { get; set; } = "";
    [ObservableProperty] public partial string ActionText { get; set; } = "";
    [ObservableProperty] public partial bool IsEmployed { get; set; }
    [ObservableProperty] public partial double SalaryPerSecond { get; set; }
    [ObservableProperty] public partial double ReputationPerSecond { get; set; }
    [ObservableProperty] public partial string ExperienceText { get; set; } = "";
    [ObservableProperty] public partial bool ShowReputationProgress { get; set; }
    [ObservableProperty] public partial double ReputationProgress { get; set; }
    [ObservableProperty] public partial string ReputationText { get; set; } = "";
    [ObservableProperty] public partial string ReputationTooltip { get; set; } = "";

    public void Update(WorkCareerView view, double reputation)
    {
        RankTitle = view.RankTitle;
        IsEmployed = view.IsEmployed;
        RankLabel = view.IsEmployed ? "Current rank" : "Entry rank";
        ActionText = view.IsEmployed ? $"Work as {view.RankTitle}" : $"Apply as {view.RankTitle}";
        SalaryPerSecond = view.SalaryPerSecond;
        ReputationPerSecond = view.ReputationPerSecond;
        ExperienceText = ActivityText.Skills(view.ExperiencePerSecond, "0.##") + " XP/s";
        nextRankReputation = view.NextRankReputation;
        UpdateReputation(reputation);
    }

    /// <summary>Recomputes the promotion progress; called every tick while this company's job is running.</summary>
    public void UpdateReputation(double reputation)
    {
        var next = nextRankReputation;
        ShowReputationProgress = IsEmployed && next is > 0;
        ReputationProgress = next is > 0 ? Math.Clamp(reputation / next.Value, 0, 1) : 0;
        ReputationText = next is > 0 ? $"Reputation {reputation:N0} / {next.Value:N0} toward the next promotion" : "";
        ReputationTooltip = next is > 0
            ? $"{CompanyName} reputation: {reputation:N2}\nNext promotion: {next.Value:N2}\nRemaining: {Math.Max(0, next.Value - reputation):N2}"
            : $"{CompanyName} reputation: {reputation:N2}";
    }
}
