using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel(
    WorkspaceMenuViewModel menu,
    TerminalViewModel terminal,
    StatsViewModel stats,
    DebugViewModel debug) : ObservableObject
{
    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; } = menu;

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; } = stats;

    [ObservableProperty]
    public partial DebugViewModel Debug { get; set; } = debug;

    [ObservableProperty]
    public partial TerminalViewModel Terminal { get; set; } = terminal;
}
