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

/// <summary>Shared behaviour of the Study and Training pages: pick a facility, see what each course costs and awards there.</summary>
public abstract partial class CoursePageViewModel : ActivityPageViewModelBase
{
    private IReadOnlyDictionary<string, SkillThresholdView> thresholds = new Dictionary<string, SkillThresholdView>();

    protected CoursePageViewModel(IGameSession session) : base(session)
    {
    }

    public ObservableCollection<FacilityItemViewModel> Facilities { get; } = [];
    public ObservableCollection<CourseItemViewModel> Courses { get; } = [];

    [ObservableProperty] public partial FacilityItemViewModel? SelectedFacility { get; set; }

    protected abstract ActivityArea Area { get; }

    /// <summary>Training shows skill levels and time to the next level; Study does not.</summary>
    protected virtual bool LoadsSkillProgress => false;

    internal void Apply(CourseAreaView area)
    {
        CollectionSync.Update(
            Facilities,
            area.Facilities,
            facility => facility.Id,
            item => item.Id,
            facility => new FacilityItemViewModel(facility),
            (item, facility) => item.Update(facility));
        var selected = Facilities.FirstOrDefault(facility => facility.Id == SelectedFacility?.Id) ?? Facilities.FirstOrDefault();
        MarkSelected(selected);
        CollectionSync.Update(
            Courses,
            area.Courses,
            course => course.Id,
            item => item.Id,
            course => new CourseItemViewModel(course),
            (item, course) => item.Update(course));
        ApplyFacility();
    }

    internal void ApplyProgress(SkillProgressView progress)
    {
        thresholds = progress.Skills.ToDictionary(skill => skill.Skill, StringComparer.Ordinal);
        UpdateProgress(Session.Current.Current);
    }

    protected override void OnViewChanged(GameDynamicView view)
    {
        base.OnViewChanged(view);
        UpdateProgress(view);
    }

    protected override async Task LoadAsync(IGame game, IGameQueries queries)
    {
        var configuration = await queries.QueryAsync(new GetActivityConfigurationQuery()).ConfigureAwait(false);
        var area = Area == ActivityArea.Study ? configuration.Study : configuration.Training;
        var progress = LoadsSkillProgress
            ? await queries.QueryAsync(new GetSkillProgressQuery()).ConfigureAwait(false)
            : null;
        await ApplyAsync(game, () =>
        {
            Apply(area);
            if (progress is not null) ApplyProgress(progress);
        });
    }

    [RelayCommand]
    private void SelectFacility(FacilityItemViewModel? facility)
    {
        if (facility is null) return;
        MarkSelected(facility);
        ApplyFacility();
    }

    [RelayCommand]
    private Task StartAsync(CourseItemViewModel? course)
    {
        if (course is null) return Task.CompletedTask;
        if (!course.IsAvailable)
        {
            Status = "This course is not available at the selected facility.";
            return Task.CompletedTask;
        }
        if (SelectedFacility is null)
        {
            Status = "Choose a facility first.";
            return Task.CompletedTask;
        }

        return SubmitAsync(
            new StartActivityCommand(Area, course.Id, FacilityId: SelectedFacility.Id),
            "The course could not be started.");
    }

    private void MarkSelected(FacilityItemViewModel? selected)
    {
        foreach (var facility in Facilities) facility.IsSelected = ReferenceEquals(facility, selected);
        SelectedFacility = selected;
    }

    private void ApplyFacility()
    {
        foreach (var course in Courses) course.ApplyFacility(SelectedFacility?.Id);
    }

    private void UpdateProgress(GameDynamicView view)
    {
        if (!LoadsSkillProgress) return;
        foreach (var course in Courses)
        {
            if (course.PrimarySkill.Length == 0 || !thresholds.TryGetValue(course.PrimarySkill, out var threshold)) continue;
            if (!view.SkillExperience.TryGetValue(course.PrimarySkill, out var experience)) continue;
            var level = view.SkillLevels.TryGetValue(course.PrimarySkill, out var current) ? current : threshold.Level;
            course.UpdateProgress(level, experience, threshold.ExperienceAtLevel, threshold.ExperienceForNextLevel);
        }
    }
}

public sealed partial class StudyPageViewModel(IGameSession session) : CoursePageViewModel(session)
{
    protected override ActivityArea Area => ActivityArea.Study;
}

public sealed partial class TrainingPageViewModel(IGameSession session) : CoursePageViewModel(session)
{
    protected override ActivityArea Area => ActivityArea.Training;
    protected override bool LoadsSkillProgress => true;
}

public sealed partial class FacilityItemViewModel : ObservableObject
{
    public FacilityItemViewModel(FacilityView view)
    {
        Id = view.Id;
        Update(view);
    }

    public string Id { get; }

    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string Modifiers { get; set; } = "";
    [ObservableProperty] public partial bool IsSelected { get; set; }

    public void Update(FacilityView view)
    {
        Name = view.Name;
        Modifiers = $"XP ×{view.ExperienceMultiplier:0.##} · cost ×{view.CostMultiplier:0.##}";
    }
}

public sealed partial class CourseItemViewModel : ObservableObject
{
    private CourseView view;
    private string? facilityId;

    public CourseItemViewModel(CourseView view)
    {
        this.view = view;
        Id = view.Id;
        Name = view.Name;
        PrimarySkill = view.Offers.FirstOrDefault()?.ExperiencePerSecond.FirstOrDefault()?.Skill ?? "";
        ApplyFacility(null);
    }

    public string Id { get; }
    public string Name { get; }

    /// <summary>The skill the course trains; courses in the authored content train one skill.</summary>
    public string PrimarySkill { get; }

    [ObservableProperty] public partial bool IsAvailable { get; set; }
    [ObservableProperty] public partial string CostText { get; set; } = "";
    [ObservableProperty] public partial string ExperienceText { get; set; } = "";
    [ObservableProperty] public partial string EfficiencyText { get; set; } = "";
    [ObservableProperty] public partial double ExperiencePerSecond { get; set; }
    [ObservableProperty] public partial int Level { get; set; }
    [ObservableProperty] public partial double LevelProgress { get; set; }
    [ObservableProperty] public partial string EtaText { get; set; } = "";

    public void Update(CourseView updated)
    {
        view = updated;
        ApplyFacility(facilityId);
    }

    public void ApplyFacility(string? selectedFacilityId)
    {
        facilityId = selectedFacilityId;
        var offer = view.Offers.FirstOrDefault(item => item.FacilityId == selectedFacilityId);
        IsAvailable = offer is not null;
        if (offer is null)
        {
            CostText = "";
            ExperienceText = "";
            EfficiencyText = "";
            ExperiencePerSecond = 0;
            return;
        }

        var experience = offer.ExperiencePerSecond.Sum(item => item.Value);
        ExperiencePerSecond = experience;
        ExperienceText = ActivityText.Skills(offer.ExperiencePerSecond, "0.##") + " XP/s";
        CostText = offer.CostPerSecond == 0 ? "Free" : $"${offer.CostPerSecond:N2}/s";
        EfficiencyText = offer.CostPerSecond == 0
            ? "No cost"
            : experience > 0 ? $"${(double)offer.CostPerSecond / experience:N2} per XP" : "";
    }

    public void UpdateProgress(int level, double experience, double experienceAtLevel, double experienceForNextLevel)
    {
        Level = level;
        var span = experienceForNextLevel - experienceAtLevel;
        LevelProgress = span > 0 ? Math.Clamp((experience - experienceAtLevel) / span, 0, 1) : 0;
        var rate = view.Offers.FirstOrDefault(item => item.FacilityId == facilityId)?.ExperiencePerSecond
            .FirstOrDefault(item => item.Skill == PrimarySkill)?.Value ?? 0;
        EtaText = rate > 0 ? ActivityText.Duration((experienceForNextLevel - experience) / rate) : "";
    }
}
