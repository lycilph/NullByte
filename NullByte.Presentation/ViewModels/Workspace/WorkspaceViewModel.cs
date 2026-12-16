using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.GameRuntime;
using NullByte.Core.GameRuntime.Queries;
using NullByte.Core.GameRuntime.Views;
using NullByte.ViewModels.Shell;
using NullByte.ViewModels.Workspace.Activities;
using System.Windows;
using System.Windows.Threading;
using System.Reactive.Linq;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceViewModel : ObservableObject, IDisposable, IDebugPanelHost
{
    private readonly IGameSession session;
    private IDisposable? gameViewSubscription;
    private readonly TerminalViewModel terminal;
    private readonly JournalViewModel journal;
    private readonly bool ownsJournal;
    private readonly BotnetPageViewModel botnet;
    private readonly CloudServersPageViewModel cloudServers;
    private readonly DarkWebPageViewModel? darkWeb;
    private readonly IReadOnlyDictionary<string, ActivityPageViewModelBase> activities;
    private readonly WorkspaceSessionTimeDisplay sessionTimeDisplay;
    private int disposed;

    public event Action? SystemRequested;

    /// <summary>Raised when the menu asks for the network map; the shell opens it as a temporary full-window page.</summary>
    public event Action? NetworkMapRequested;

    public WorkspaceViewModel(
        WorkspaceMenuViewModel menu,
        TerminalViewModel terminal,
        BotnetPageViewModel botnet,
        CloudServersPageViewModel cloudServers,
        ActiveActivityViewModel activeActivity,
        WorkPageViewModel workPage,
        StudyPageViewModel studyPage,
        TrainingPageViewModel trainingPage,
        CrimePageViewModel crimePage,
        FactionsPageViewModel factionsPage,
        AugmentationsPageViewModel augmentationsPage,
        IGameSession session,
        StatsViewModel stats,
        DarkWebPageViewModel? darkWeb = null,
        JournalViewModel? journal = null)
    {
        Menu = menu;
        this.session = session;
        session.Changed += OnSessionChanged;
        SubscribeToGame(session.Current);
        sessionTimeDisplay = new WorkspaceSessionTimeDisplay(
            session, Application.Current?.Dispatcher ?? Dispatcher.CurrentDispatcher);
        sessionTimeDisplay.PropertyChanged += OnSessionTimeDisplayChanged;
        this.terminal = terminal;
        ownsJournal = journal is null;
        this.journal = journal ?? new JournalViewModel(session);
        this.botnet = botnet;
        this.cloudServers = cloudServers;
        this.darkWeb = darkWeb;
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
        terminal.JournalOpenRequested += ShowJournal;
        this.journal.ReturnToTerminalRequested += ShowTerminal;
        this.journal.PropertyChanged += OnJournalPropertyChanged;
        Menu.SystemRequested += OnSystemRequested;
        Menu.BotnetRequested += ShowBotnet;
        Menu.CloudServersRequested += ShowCloudServers;
        Menu.DarkWebRequested += ShowDarkWeb;
        Menu.NetworkMapRequested += OnNetworkMapRequested;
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

    public bool IsTerminalTabActive => ReferenceEquals(MainContent, terminal);

    public bool IsJournalTabActive => ReferenceEquals(MainContent, journal);

    /// <summary>True while a guide newer than the last one seen awaits in the journal tab.</summary>
    public bool HasNewJournalGuide => journal.HasNewGuide;

    /// <summary>False until <c>host.controls</c> unlocks (first <c>status</c> in Tutorial); hides the journal tab.</summary>
    public bool IsJournalTabVisible => journal.IsJournalAvailable;

    partial void OnMainContentChanged(object value)
    {
        OnPropertyChanged(nameof(IsTerminalTabActive));
        OnPropertyChanged(nameof(IsJournalTabActive));
        journal.SetOpened(ReferenceEquals(value, journal));
    }

    private void OnJournalPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(JournalViewModel.HasNewGuide))
            OnPropertyChanged(nameof(HasNewJournalGuide));

        if (args.PropertyName == nameof(JournalViewModel.IsJournalAvailable))
        {
            OnPropertyChanged(nameof(IsJournalTabVisible));
            if (!journal.IsJournalAvailable && IsJournalTabActive)
                MainContent = terminal;
        }
    }

    [RelayCommand]
    private void ShowTerminalTab() => MainContent = terminal;

    [RelayCommand]
    private void ShowJournalTab()
    {
        if (journal.IsJournalAvailable)
            MainContent = journal;
    }

    private void ShowJournal()
    {
        if (journal.IsJournalAvailable)
            MainContent = journal;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref disposed, 1) != 0) return;
        session.Changed -= OnSessionChanged;
        gameViewSubscription?.Dispose();
        gameViewSubscription = null;
        terminal.JournalOpenRequested -= ShowJournal;
        journal.ReturnToTerminalRequested -= ShowTerminal;
        journal.PropertyChanged -= OnJournalPropertyChanged;
        // An injected journal is an app-lifetime singleton (like the terminal): it stays
        // subscribed to session replacement across workspace navigation and resets itself
        // per game. Disposing it here would freeze it on the first run's guides forever.
        // Only a locally created fallback instance is owned (and disposed) by this workspace.
        if (ownsJournal)
            journal.Dispose();
        Menu.SystemRequested -= OnSystemRequested;
        Menu.BotnetRequested -= ShowBotnet;
        Menu.CloudServersRequested -= ShowCloudServers;
        Menu.DarkWebRequested -= ShowDarkWeb;
        Menu.NetworkMapRequested -= OnNetworkMapRequested;
        if (darkWeb is not null) darkWeb.ProgramsChanged -= OnProgramsChanged;
        Menu.ActivityRequested -= ShowActivity;
        Menu.FactionsRequested -= ShowFactions;
        Menu.AugmentationsRequested -= ShowAugmentations;
        if (activities["Augmentations"] is AugmentationsPageViewModel augmentationsPage)
            augmentationsPage.InstallationCompleted -= ShowTerminal;
        darkWeb?.Dispose();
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
    private void OnNetworkMapRequested() => NetworkMapRequested?.Invoke();
    private async void OnProgramsChanged() => await RefreshMapAvailabilityAsync();
    // The map page itself is a transient shell page; the workspace only needs
    // the ownership answer for the menu entry, queried directly here.
    private async Task RefreshMapAvailabilityAsync()
    {
        if (session.Current is not IGameQueries queries)
        {
            Menu.CanOpenNetworkMap = false;
            return;
        }

        try
        {
            var catalog = await queries.QueryAsync(new GetProgramCatalogQuery());
            Menu.CanOpenNetworkMap = catalog.Any(program => program.Id == "network-map" && program.IsOwned);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ObjectDisposedException)
        {
            System.Diagnostics.Trace.TraceError("Could not check network map availability: {0}", exception);
        }
    }
    private void ShowActivity(string kind)
    {
        if (activities.TryGetValue(kind, out var page)) MainContent = page;
    }
}
