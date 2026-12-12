using CommunityToolkit.Mvvm.ComponentModel;
using System.Windows;
using System.Windows.Threading;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject, IDisposable
{
    private readonly EditorViewModel editor;
    private readonly TerminalViewModel terminal;
    private readonly BotnetViewModel botnet;
    private readonly CloudServersViewModel cloudServers;
    private readonly DarkWebViewModel? darkWeb;
    private readonly NetworkMapViewModel? networkMap;
    private readonly IReadOnlyDictionary<string, ActivityPageViewModelBase> activities;
    private readonly WorkspaceSessionTimeDisplay sessionTimeDisplay;
    private int disposed;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        EditorViewModel editor,
        BotnetViewModel botnet,
        CloudServersViewModel cloudServers,
        ActiveActivityViewModel activeActivity,
        WorkPageViewModel workPage,
        StudyPageViewModel studyPage,
        TrainingPageViewModel trainingPage,
        CrimePageViewModel crimePage,
        FactionsPageViewModel factionsPage,
        AugmentationsPageViewModel augmentationsPage,
        IGameSession session,
        StatsViewModel stats,
        DebugViewModel debug,
        DarkWebViewModel? darkWeb = null,
        NetworkMapViewModel? networkMap = null)
    {
        Menu = menu;
        sessionTimeDisplay = new WorkspaceSessionTimeDisplay(
            session, Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        sessionTimeDisplay.PropertyChanged += OnSessionTimeDisplayChanged;
        this.terminal = terminal;
        this.editor = editor;
        this.botnet = botnet;
        this.cloudServers = cloudServers;
        this.darkWeb = darkWeb;
        this.networkMap = networkMap;
        ActiveActivity = activeActivity;
        activities = new Dictionary<string, ActivityPageViewModelBase>(StringComparer.Ordinal)
        {
            ["Work"] = workPage,
            ["Study"] = studyPage,
            ["Training"] = trainingPage,
            ["Crime"] = crimePage,
            ["Factions"] = factionsPage,
            ["Augmentations"] = augmentationsPage
        };
        Stats = stats;
        Debug = debug;
        MainContent = terminal;
        Menu.EditorRequested += ShowEditor;
        editor.ExitRequested += OnEditorExitRequested;
        terminal.EditorOpenRequested += OnEditorOpenRequested;
        Menu.BotnetRequested += ShowBotnet;
        Menu.CloudServersRequested += ShowCloudServers;
        Menu.DarkWebRequested += ShowDarkWeb;
        Menu.NetworkMapRequested += ShowNetworkMap;
        if (darkWeb is not null) darkWeb.ProgramsChanged += OnProgramsChanged;
        _ = RefreshMapAvailabilityAsync();
        Menu.ActivityRequested += ShowActivity;
        Menu.FactionsRequested += ShowFactions;
        Menu.AugmentationsRequested += ShowAugmentations;
        augmentationsPage.InstallationCompleted += ShowTerminal;
    }

    [ObservableProperty]
    public partial WorkspaceMenuViewModel Menu { get; set; }

    /// <summary>
    /// Owns the focused-activity dialog projection. It is not bound in the
    /// workspace view; the dialog service hosts it while an activity is focused.
    /// </summary>
    public ActiveActivityViewModel ActiveActivity { get; }

    [ObservableProperty]
    public partial StatsViewModel Stats { get; set; }

    public string ElapsedTimeDisplay => sessionTimeDisplay.Display;

    [ObservableProperty]
    public partial DebugViewModel Debug { get; set; }

    [ObservableProperty]
    public partial object MainContent { get; set; }

    /// <summary>The editor, shown full-window over the workspace while <see cref="IsEditorOpen"/> is set.</summary>
    public EditorViewModel Editor => editor;

    /// <summary>True while the editor overlays the whole workspace (menu and stats hidden underneath).</summary>
    [ObservableProperty]
    public partial bool IsEditorOpen { get; set; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        Menu.EditorRequested -= ShowEditor;
        editor.ExitRequested -= OnEditorExitRequested;
        terminal.EditorOpenRequested -= OnEditorOpenRequested;
        Menu.BotnetRequested -= ShowBotnet;
        Menu.CloudServersRequested -= ShowCloudServers;
        Menu.DarkWebRequested -= ShowDarkWeb;
        Menu.NetworkMapRequested -= ShowNetworkMap;
        if (darkWeb is not null) darkWeb.ProgramsChanged -= OnProgramsChanged;
        Menu.ActivityRequested -= ShowActivity;
        Menu.FactionsRequested -= ShowFactions;
        Menu.AugmentationsRequested -= ShowAugmentations;
        if (activities["Augmentations"] is AugmentationsPageViewModel augmentationsPage)
            augmentationsPage.InstallationCompleted -= ShowTerminal;
        editor.Dispose();
        darkWeb?.Dispose();
        networkMap?.Dispose();
        sessionTimeDisplay.PropertyChanged -= OnSessionTimeDisplayChanged;
        sessionTimeDisplay.Dispose();
        foreach (var page in activities.Values) page.Dispose();
        ActiveActivity.Dispose();
    }

    private void OnSessionTimeDisplayChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(WorkspaceSessionTimeDisplay.Display))
            OnPropertyChanged(nameof(ElapsedTimeDisplay));
    }

    private void ShowTerminal() => MainContent = terminal;

    private void ShowEditor() => IsEditorOpen = true;

    private void OnEditorExitRequested() => IsEditorOpen = false;

    private async void OnEditorOpenRequested(string path)
    {
        try
        {
            if (await editor.OpenFileAsync(path, createIfMissing: true))
                IsEditorOpen = true;
        }
        catch (Exception exception)
        {
            System.Diagnostics.Trace.TraceError("Could not open editor file '{0}': {1}", path, exception);
        }
    }

    private void ShowBotnet() => MainContent = botnet;
    private void ShowCloudServers() => MainContent = cloudServers;
    private void ShowFactions() { if (activities.TryGetValue("Factions", out var page)) MainContent = page; }
    private void ShowAugmentations() { if (activities.TryGetValue("Augmentations", out var page)) MainContent = page; }
    private void ShowDarkWeb() { if (darkWeb is not null) MainContent = darkWeb; }
    private void ShowNetworkMap() { if (networkMap is not null) MainContent = networkMap; }
    private async void OnProgramsChanged() => await RefreshMapAvailabilityAsync();
    private async Task RefreshMapAvailabilityAsync() { if (networkMap is not null) await networkMap.RefreshAvailabilityAsync(); Menu.CanOpenNetworkMap = networkMap?.IsUnlocked == true; }
    private void ShowActivity(string kind)
    {
        if (activities.TryGetValue(kind, out var page)) MainContent = page;
    }
}
