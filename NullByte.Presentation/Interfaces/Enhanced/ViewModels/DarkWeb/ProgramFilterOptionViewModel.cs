using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;

public sealed partial class ProgramFilterOptionViewModel : ObservableObject
{
    public ProgramFilterOptionViewModel(ProgramListingFilter filter, string label)
    {
        Filter = filter;
        Label = label;
    }

    public ProgramListingFilter Filter { get; }

    public string Label { get; }

    [ObservableProperty]
    public partial int Count { get; set; }

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    public string AutomationName => $"{Label}, {Count} {(Count == 1 ? "program" : "programs")}";

    public string SelectionStatus => IsSelected ? "Selected" : "Not selected";

    public void Update(int count, bool isSelected)
    {
        Count = count;
        IsSelected = isSelected;
    }

    partial void OnCountChanged(int value) => OnPropertyChanged(nameof(AutomationName));

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(SelectionStatus));
}
