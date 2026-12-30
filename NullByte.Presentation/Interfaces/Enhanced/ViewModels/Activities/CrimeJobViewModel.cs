using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;

public sealed partial class CrimeJobViewModel : ObservableObject
{
    public CrimeJobViewModel(string id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Id = id;
        Name = name ?? string.Empty;
    }

    public string Id { get; }

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string RiskText { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [ObservableProperty]
    public partial bool IsRunning { get; set; }
}
