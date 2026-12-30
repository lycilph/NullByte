using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class WorkCompanyViewModel : ObservableObject
{
    public WorkCompanyViewModel(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Name = name ?? string.Empty;
    }

    public string Id { get; }

    public string Monogram => WorkAdvisor.Monogram(Name);

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string DetailText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsOnShift { get; set; }

    partial void OnNameChanged(string value) => OnPropertyChanged(nameof(Monogram));
}

public sealed partial class WorkCareerViewModel : ObservableObject
{
    public WorkCareerViewModel(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Name = name ?? string.Empty;
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}

public sealed partial class WorkRankViewModel : ObservableObject
{
    public WorkRankViewModel(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
    }

    public string Id { get; }

    [ObservableProperty]
    public partial int Number { get; set; }

    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SalaryText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string RequirementsText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string StatusText { get; set; } = "UPCOMING";

    [ObservableProperty]
    public partial string AutomationName { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowRequirements { get; set; } = true;

    [ObservableProperty]
    public partial bool IsCurrent { get; set; }

    [ObservableProperty]
    public partial bool IsNext { get; set; }

    [ObservableProperty]
    public partial bool IsEntry { get; set; }

    [ObservableProperty]
    public partial bool IsPassed { get; set; }

    [ObservableProperty]
    public partial bool IsUpcoming { get; set; } = true;
}

public sealed partial class PromotionRequirementViewModel : ObservableObject
{
    public PromotionRequirementViewModel(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        Key = key;
    }

    public string Key { get; }

    [ObservableProperty]
    public partial string Label { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string ValueText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial double Progress { get; set; }

    [ObservableProperty]
    public partial bool IsMet { get; set; }

    [ObservableProperty]
    public partial string AutomationName { get; set; } = string.Empty;
}
