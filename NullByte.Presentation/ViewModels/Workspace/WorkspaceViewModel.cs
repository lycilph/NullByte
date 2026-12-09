using CommunityToolkit.Mvvm.ComponentModel;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject
{
    private readonly EditorViewModel editor;
    private readonly BotnetViewModel botnet;
    private readonly IReadOnlyDictionary<string, ActivityPageViewModel> activities;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        EditorViewModel editor,
        BotnetViewModel botnet,
        ActivityPageViewModel workPage,
        ActivityPageViewModel studyPage,
        ActivityPageViewModel trainingPage,
        ActivityPageViewModel crimePage,
        StatsViewModel stats,
        DebugViewModel debug)
    {
        Menu = menu;
        this.editor = editor;
        this.botnet = botnet;
        activities = new Dictionary<string, ActivityPageViewModel>(StringComparer.Ordinal)
        {
            ["Work"] = workPage,
            ["Study"] = studyPage,
            ["Training"] = trainingPage,
            ["Crime"] = crimePage
        };
        foreach (var (area, page) in activities) page.SelectArea(area);
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.EditorRequested += ShowEditor;
        Menu.BotnetRequested += ShowBotnet;
        Menu.ActivityRequested += ShowActivity;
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
    private void ShowActivity(string kind)
    {
        if (activities.TryGetValue(kind, out var page)) MainContent = page;
    }
}
