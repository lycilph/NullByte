using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial TerminalViewModel Terminal { get; set; }

    [ObservableProperty]
    public partial DeveloperToolsViewModel? DeveloperTools { get; set; }

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        StatsViewModel stats,
        DeveloperToolsViewModel? developerTools = null)
    {
        Menu = menu;
        Terminal = terminal;
        Stats = stats;
        DeveloperTools = developerTools;
    }
}
