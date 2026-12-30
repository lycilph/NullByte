using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class CrimeOddsViewModel : ObservableObject
{
    public CrimeOddsViewModel(string skillId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillId);
        SkillId = skillId;
        SkillName = NullByte.Core.Gameplay.Skills.SkillIds.GetDisplayName(skillId);
    }

    public string SkillId { get; }

    public string SkillName { get; }

    [ObservableProperty]
    public partial string LevelText { get; set; } = "level —";

    [ObservableProperty]
    public partial string WeightShareText { get; set; } = "0%";

    [ObservableProperty]
    public partial double WeightShare { get; set; }
}
