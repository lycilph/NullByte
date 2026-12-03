using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    public partial ObservableObject Menu { get; set; } = new MainMenuViewModel();

    [ObservableProperty]
    public partial ObservableObject Stats { get; set; } = new MainStatsViewModel();

    [ObservableProperty]
    public partial ObservableObject Terminal { get; set; } = new MainTerminalViewModel();
}
