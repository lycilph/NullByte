using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly EditorViewModel editor;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        EditorViewModel editor,
        StatsViewModel stats,
        DebugViewModel debug)
    {
        Menu = menu;
        this.editor = editor;
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.EditorRequested += ShowEditor;
    }

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    [ObservableProperty]
    public partial DebugViewModel Debug { get; set; }

    [ObservableProperty]
    public partial object MainContent { get; set; }

    private void ShowEditor() => MainContent = editor;
}
