using CommunityToolkit.Mvvm.ComponentModel;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Views;
using NullByte.ViewModels.Shell;
using System.Windows;
using System.Windows.Threading;
using System.Reactive.Linq;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject, IDisposable, IDebugPanelHost
{
    private readonly IGameSession session;
    private IDisposable? gameViewSubscription;
    private readonly TerminalViewModel terminal;
    private readonly BotnetViewModel botnet;
    private readonly CloudServersViewModel cloudServers;
    private readonly DarkWebViewModel? darkWeb;
    private readonly NetworkMapViewModel? networkMap;
    private readonly IReadOnlyDictionary<string, ActivityPageViewModelBase> activities;
    private readonly WorkspaceSessionTimeDisplay sessionTimeDisplay;
    private int disposed;

    public event Action? SystemRequested;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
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
        DarkWebViewModel? darkWeb = null,
        NetworkMapViewModel? networkMap = null)
    {
        Menu = menu;
        this.session = session;
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
        sessionTimeDisplay = new WorkspaceSessionTimeDisplay(
            session, Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        sessionTimeDisplay.PropertyChanged += OnSessionTimeDisplayChanged;
        this.terminal = terminal;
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
        MainContent = terminal;
        Menu.SystemRequested += OnSystemRequested;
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
    public partial object MainContent { get; set; }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        gameViewSubscription?.Dispose();
        gameViewSubscription = null;
        Menu.SystemRequested -= OnSystemRequested;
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

    private void OnSystemRequested() => SystemRequested?.Invoke();

    private void OnSessionChanged(IGame game) => SubscribeToGame(game);

    private void SubscribeToGame(IGame game)
    {
        gameViewSubscription?.Dispose();
        UpdateMenuAvailability(game.Current);
        gameViewSubscription = game.Views.Subscribe(
            UpdateMenuAvailability,
            error => System.Diagnostics.Trace.TraceError("Workspace game-view stream failed: {0}", error));
    }

    private void UpdateMenuAvailability(GameDynamicView view)
    {
        void Update()
        {
            Menu.PendingDialogueSceneCount = view.PendingDialogueSceneIds.Length;
            Menu.SetAvailableCapabilities(view.AvailableCapabilityIds);
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            Update();
        else
            dispatcher.BeginInvoke(new Action(Update));
    }

    private void ShowTerminal() => MainContent = terminal;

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
