using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels;

public partial class MainViewModel : ObservableObject
{
    [ObservableProperty]
    public partial MainMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial MainStatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial MainTerminalViewModel Terminal { get; set; }

    public MainViewModel(MainMenuViewModel menu, MainTerminalViewModel terminal, MainStatsViewModel stats)
    {
        Menu = menu;
        Terminal = terminal;
        Stats = stats;
    }
}
