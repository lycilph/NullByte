using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime.Queries;

namespace NullByte.ViewModels.Workspace.Activities;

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
