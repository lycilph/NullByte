using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Catalogs;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using System.Collections.ObjectModel;

namespace NullByte.ViewModels.Workspace.Activities;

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
