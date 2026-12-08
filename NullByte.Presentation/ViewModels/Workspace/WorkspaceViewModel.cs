using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly TerminalViewModel terminal;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        StatsViewModel stats,
        DebugViewModel debug)
    {
        Menu = menu;
        this.terminal = terminal;
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.SpikeViewRequested += ShowSpikeView;
    }

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial DebugViewModel Debug { get; set; }

    [ObservableProperty]
    public partial object MainContent { get; set; }

    private void ShowSpikeView() => MainContent = new AvalonEditSpikeViewModel();
}
