using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class TrainingSkillViewModel : ObservableObject
{
    public TrainingSkillViewModel(string skillId, string displayName, string regionName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillId);
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        ArgumentException.ThrowIfNullOrWhiteSpace(regionName);
        SkillId = skillId;
        DisplayName = displayName;
        RegionName = regionName;
        LevelText = $"{displayName}, level 1";
        ProgressText = "0% to level 2";
        SummaryText = $"{regionName} · next in —";
        RateText = $"{displayName} rate unavailable";
        AutomationName = $"{regionName}, {displayName.ToLowerInvariant()} level 1";
    }

    public string SkillId { get; }

    public string DisplayName { get; }

    public string RegionName { get; }

    [ObservableProperty]
    public partial int Level { get; set; } = 1;

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial string LevelText { get; set; }

    [ObservableProperty]
    public partial string ProgressText { get; set; }

    [ObservableProperty]
    public partial string SummaryText { get; set; }

    [ObservableProperty]
    public partial string RateText { get; set; }

    [ObservableProperty]
    public partial string AutomationName { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsTraining { get; set; }

    [ObservableProperty]
    public partial bool IsUnavailable { get; set; }
}

public sealed class BodyScanViewModel
{
    public BodyScanViewModel(
        TrainingSkillViewModel arms,
        TrainingSkillViewModel torso,
        TrainingSkillViewModel hands,
        TrainingSkillViewModel legs)
    {
        Arms = arms;
        Torso = torso;
        Hands = hands;
        Legs = legs;
    }

    public TrainingSkillViewModel Arms { get; }

    public TrainingSkillViewModel Torso { get; }

    public TrainingSkillViewModel Hands { get; }

    public TrainingSkillViewModel Legs { get; }

    public IReadOnlyList<TrainingSkillViewModel> Regions => [Arms, Torso, Hands, Legs];
}
