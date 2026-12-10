using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime.Sessions;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly EditorViewModel editor;
    private readonly TerminalViewModel terminal;
    private readonly BotnetViewModel botnet;
    private readonly IReadOnlyDictionary<string, ActivityPageViewModelBase> activities;
    private readonly IGameSession session;
    private readonly WorkspaceSessionTimeDisplay sessionTimeDisplay;
    private int disposed;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        EditorViewModel editor,
        BotnetViewModel botnet,
        ActiveActivityViewModel activityBar,
        WorkPageViewModel workPage,
        StudyPageViewModel studyPage,
        TrainingPageViewModel trainingPage,
        CrimePageViewModel crimePage,
        IGameSession session,
        StatsViewModel stats,
        DebugViewModel debug)
    {
        Menu = menu;
        this.session = session;
        sessionTimeDisplay = new WorkspaceSessionTimeDisplay(
            session, Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        sessionTimeDisplay.PropertyChanged += OnSessionTimeDisplayChanged;
        this.terminal = terminal;
        this.editor = editor;
        this.botnet = botnet;
        ActivityBar = activityBar;
        activities = new Dictionary<string, ActivityPageViewModelBase>(StringComparer.Ordinal)
        {
            ["Work"] = workPage,
            ["Study"] = studyPage,
            ["Training"] = trainingPage,
            ["Crime"] = crimePage
        };
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.EditorRequested += ShowEditor;
        terminal.EditorOpenRequested += OnEditorOpenRequested;
        Menu.BotnetRequested += ShowBotnet;
        Menu.ActivityRequested += ShowActivity;
        
    }

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    /// <summary>The activity bar shown above whichever page is open.</summary>
    public ActiveActivityViewModel ActivityBar { get; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    public string ElapsedTimeDisplay => sessionTimeDisplay.Display;

    [ObservableProperty]
    public partial DebugViewModel Debug { get; set; }

    [ObservableProperty]
    public partial object MainContent { get; set; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Menu.EditorRequested -= ShowEditor;
        terminal.EditorOpenRequested -= OnEditorOpenRequested;
        Menu.BotnetRequested -= ShowBotnet;
        Menu.ActivityRequested -= ShowActivity;
        sessionTimeDisplay.PropertyChanged -= OnSessionTimeDisplayChanged;
        sessionTimeDisplay.Dispose();
        foreach (var page in activities.Values) page.Dispose();
        ActivityBar.Dispose();
    }

    private void OnSessionTimeDisplayChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(WorkspaceSessionTimeDisplay.Display))
            OnPropertyChanged(nameof(ElapsedTimeDisplay));
    }

    private void ShowEditor() => MainContent = editor;

    private async void OnEditorOpenRequested(string path)
    {
        try
        {
            if (await editor.OpenFileAsync(path, createIfMissing: true))
                MainContent = editor;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not open editor file '{0}': {1}", path, exception);
        }
    }

    private void ShowBotnet() => MainContent = botnet;
    private void ShowActivity(string kind)
    {
        if (activities.TryGetValue(kind, out var page)) MainContent = page;
    }
}
