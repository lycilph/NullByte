using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace.Activities;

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
