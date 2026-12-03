using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty] private MainMenuViewModel _menu;
    [ObservableProperty] private MainStatsViewModel _stats;
    [ObservableProperty] private MainTerminalViewModel _terminal;

    public MainViewModel(MainMenuViewModel menu, MainTerminalViewModel terminal, MainStatsViewModel stats)
    {
        _menu = menu;
        _terminal = terminal;
        _stats = stats;
    }
}
