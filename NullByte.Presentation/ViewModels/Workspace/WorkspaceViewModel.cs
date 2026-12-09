using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly EditorViewModel editor;
    private readonly BotnetViewModel botnet;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        EditorViewModel editor,
        BotnetViewModel botnet,
        StatsViewModel stats,
        DebugViewModel debug)
    {
        Menu = menu;
        this.editor = editor;
        this.botnet = botnet;
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.EditorRequested += ShowEditor;
        Menu.BotnetRequested += ShowBotnet;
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

    private void ShowBotnet() => MainContent = botnet;
}
