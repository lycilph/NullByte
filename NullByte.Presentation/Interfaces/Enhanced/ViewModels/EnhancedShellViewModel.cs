using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Core.Gameplay.Activities;
using NullByte.Core.Gameplay.Chronicle;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using System.ComponentModel;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Activities;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.Backchannel;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.DarkWeb;
using NullByte.Presentation.Interfaces.Enhanced.ViewModels.NetworkMap;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.Scripting;
using NullByte.Presentation.Shared.ViewModels;
using System.Globalization;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Botnet,
    CloudServers,
    Work,
    Study,
    Training,
    Crime,
    Factions,
    Augmentations,
    System,
    NetworkMap,
    DarkWeb,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
    private readonly IDispatcher dispatcher;
    private readonly ActivityPresenter activity;
    private readonly IInterfaceSelection interfaces;
    private readonly INewGameService? newGames;
    private readonly ViewProjection elapsedProjection;
    private readonly ViewProjection unlockProjection;
    private readonly ViewProjection dialogueBadgeProjection;
    private string[] unlocked = [];
    private bool disposed;

    public EnhancedShellViewModel(
        IGameSession game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        IInterfaceSelection interfaces,
        ISaveGameService? saves,
        IDispatcher dispatcher,
        ISettingsService? settings = null,
        INewGameService? newGames = null,
        IEditorScriptService? editorScripts = null,
        IDialogService? dialogService = null,
        IScriptSuspender? scriptSuspender = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(interfaces);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.dispatcher = dispatcher;
        this.activity = activity;
        this.interfaces = interfaces;
        this.newGames = newGames;
        Workspace = new EnhancedWorkspaceViewModel(game, terminal, activity, dispatcher);
        Botnet = new BotnetViewModel(game, dispatcher);
        Cloud = new CloudServersViewModel(game, dispatcher);
        Work = new WorkPageViewModel(game, activity, dispatcher);
        Study = new StudyPageViewModel(game, activity, dispatcher);
        Training = new TrainingPageViewModel(game, activity, dispatcher);
        Crime = new CrimePageViewModel(
            game,
            activity,
            dispatcher,
            ShowTrainingForSkillAsync,
            ShowStudyForSkillAsync);
        Factions = new FactionsPageViewModel(game, activity, dispatcher, OpenBrokerAsync);
        Augmentations = new AugmentationsPageViewModel(game, dispatcher, scriptSuspender, JoinFactionFromAugmentationsAsync);
        Stats = new EnhancedStatsViewModel(game, activity, dispatcher, saves);
        System = new SystemChannelViewModel(game, dispatcher, CloseSystemCommand);
        NetworkMap = new NetworkMapPageViewModel(game, dispatcher, CloseNetworkMapCommand);
        DarkWeb = new DarkWebPageViewModel(game, dispatcher);
        Settings = new EnhancedSettingsViewModel(interfaces, settings, newGames, game, dispatcher, dialogService);
        Editor = new EditorWorkspaceViewModel(
            game,
            dispatcher,
            editorScripts,
            dialogService,
            () => CloseEditor(),
            OpenSettingsFromEditor);
        Editor.SetBlocked(activity.IsBlocking);
        elapsedProjection = ViewProjection.Bind(
            game,
            dispatcher,
            _ => game.Clock,
            ApplyClock);
        unlockProjection = ViewProjection.Bind(
            game,
            dispatcher,
            static view => view.Unlocks.Unlocked.ToArray(),
            ApplyUnlocks);
        dialogueBadgeProjection = ViewProjection.Bind(
            game,
            dispatcher,
            static view => view.Narrative.NewDialogueEntryCount,
            count => NewDialogueEntryCount = count);
        activity.PropertyChanged += OnActivityPropertyChanged;
        interfaces.Changed += OnInterfaceChanged;
        if (newGames is not null)
            newGames.GameStarted += OnGameStarted;
    }

    public EnhancedWorkspaceViewModel Workspace { get; }

    public BotnetViewModel Botnet { get; }

    public CloudServersViewModel Cloud { get; }

    public WorkPageViewModel Work { get; }

    public StudyPageViewModel Study { get; }

    public TrainingPageViewModel Training { get; }

    public CrimePageViewModel Crime { get; }

    public FactionsPageViewModel Factions { get; }

    public AugmentationsPageViewModel Augmentations { get; }

    public EnhancedStatsViewModel Stats { get; }

    public EnhancedSettingsViewModel Settings { get; }

    public EditorWorkspaceViewModel Editor { get; }

    public SystemChannelViewModel System { get; }

    public NetworkMapPageViewModel NetworkMap { get; }

    public DarkWebPageViewModel DarkWeb { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShellContentVisible))]
    [NotifyPropertyChangedFor(nameof(CanOpenEditor))]
    public partial bool IsEditorActive { get; private set; }

    public bool IsShellContentVisible => !IsEditorActive && !IsSystemPage && !IsNetworkMapPage;

    public bool CanOpenEditor => !activity.IsBlocking && interfaces.EffectiveInterface == InterfaceKind.Enhanced;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkspacePage))]
    [NotifyPropertyChangedFor(nameof(IsBotnetPage))]
    [NotifyPropertyChangedFor(nameof(IsCloudServersPage))]
    [NotifyPropertyChangedFor(nameof(IsWorkPage))]
    [NotifyPropertyChangedFor(nameof(IsStudyPage))]
    [NotifyPropertyChangedFor(nameof(IsTrainingPage))]
    [NotifyPropertyChangedFor(nameof(IsCrimePage))]
    [NotifyPropertyChangedFor(nameof(IsFactionsPage))]
    [NotifyPropertyChangedFor(nameof(IsAugmentationsPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    [NotifyPropertyChangedFor(nameof(IsSystemPage))]
    [NotifyPropertyChangedFor(nameof(IsNetworkMapPage))]
    [NotifyPropertyChangedFor(nameof(IsDarkWebPage))]
    [NotifyPropertyChangedFor(nameof(IsShellContentVisible))]
    public partial EnhancedPage SelectedPage { get; set; } = EnhancedPage.Workspace;

    public bool IsWorkspacePage => SelectedPage == EnhancedPage.Workspace;

    public bool IsBotnetPage => SelectedPage == EnhancedPage.Botnet;

    public bool IsCloudServersPage => SelectedPage == EnhancedPage.CloudServers;

    public bool IsWorkPage => SelectedPage == EnhancedPage.Work;

    public bool IsStudyPage => SelectedPage == EnhancedPage.Study;

    public bool IsTrainingPage => SelectedPage == EnhancedPage.Training;

    public bool IsCrimePage => SelectedPage == EnhancedPage.Crime;

    public bool IsFactionsPage => SelectedPage == EnhancedPage.Factions;

    public bool IsAugmentationsPage => SelectedPage == EnhancedPage.Augmentations;

    public bool IsSettingsPage => SelectedPage == EnhancedPage.Settings;

    public bool IsSystemPage => SelectedPage == EnhancedPage.System;

    public bool IsNetworkMapPage => SelectedPage == EnhancedPage.NetworkMap;

    public bool IsDarkWebPage => SelectedPage == EnhancedPage.DarkWeb;

    public bool IsWorkVisible => IsPageUnlocked(EnhancedPage.Work);

    public bool IsStudyVisible => IsPageUnlocked(EnhancedPage.Study);

    public bool IsTrainingVisible => IsPageUnlocked(EnhancedPage.Training);

    public bool IsCrimeVisible => IsPageUnlocked(EnhancedPage.Crime);

    public bool IsFactionsVisible => IsPageUnlocked(EnhancedPage.Factions);

    public bool IsAugmentationsVisible => IsPageUnlocked(EnhancedPage.Augmentations);

    public bool IsNetworkMapVisible => IsPageUnlocked(EnhancedPage.NetworkMap);

    public bool IsActivitiesGroupVisible => IsWorkVisible || IsStudyVisible || IsTrainingVisible || IsCrimeVisible;

    public bool IsProgressionGroupVisible => IsFactionsVisible || IsAugmentationsVisible;

    private EnhancedPage pageBeforeSystem = EnhancedPage.Workspace;
    private EnhancedPage pageBeforeNetworkMap = EnhancedPage.Workspace;

    partial void OnSelectedPageChanged(EnhancedPage value)
    {
        CloseSystemCommand.NotifyCanExecuteChanged();
        CloseNetworkMapCommand.NotifyCanExecuteChanged();
        ShowNetworkMapCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00";

    [ObservableProperty]
    public partial string SpeedDisplay { get; set; } = "1x";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNewDialogueEntries))]
    public partial int NewDialogueEntryCount { get; private set; }

    public bool HasNewDialogueEntries => NewDialogueEntryCount > 0;

    private void ApplyClock(GameClock clock)
    {
        ElapsedTimeDisplay = ActivityDisplay.Elapsed(clock.Elapsed);
        SpeedDisplay = clock.IsPaused
            ? "Paused"
            : string.Create(CultureInfo.InvariantCulture, $"{clock.Speed:0.##}x");
    }

    public void Dispose()
    {
        disposed = true;
        if (newGames is not null)
            newGames.GameStarted -= OnGameStarted;
        elapsedProjection.Dispose();
        unlockProjection.Dispose();
        dialogueBadgeProjection.Dispose();
        activity.PropertyChanged -= OnActivityPropertyChanged;
        interfaces.Changed -= OnInterfaceChanged;
        Editor.Dispose();
        System.Dispose();
        NetworkMap.Dispose();
        DarkWeb.Dispose();
        Workspace.Dispose();
        Botnet.Dispose();
        Cloud.Dispose();
        Work.Dispose();
        Study.Dispose();
        Training.Dispose();
        Crime.Dispose();
        Factions.Dispose();
        Augmentations.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => NavigateTo(EnhancedPage.Workspace);

    [RelayCommand(CanExecute = nameof(CanShowSystem))]
    private async Task ShowSystemAsync()
    {
        if (!CanShow(EnhancedPage.System) || IsSystemPage || IsEditorActive)
            return;
        pageBeforeSystem = SelectedPage;
        NavigateTo(EnhancedPage.System);
        await System.ActivateAsync();
    }

    private bool CanShowSystem() => CanShow(EnhancedPage.System);

    [RelayCommand(CanExecute = nameof(IsSystemPage))]
    private async Task CloseSystemAsync()
    {
        if (!IsSystemPage)
            return;
        System.Deactivate();
        NavigateTo(pageBeforeSystem);
        await ActivateCurrentPageAsync();
    }

    [RelayCommand(CanExecute = nameof(CanShowNetworkMap))]
    private async Task ShowNetworkMapAsync()
    {
        if (!CanShowNetworkMap() || IsNetworkMapPage || IsEditorActive || IsSystemPage)
            return;
        pageBeforeNetworkMap = SelectedPage;
        NavigateTo(EnhancedPage.NetworkMap);
        await NetworkMap.ActivateAsync();
    }

    private bool CanShowNetworkMap() => CanShow(EnhancedPage.NetworkMap) && !IsEditorActive && !IsSystemPage;

    [RelayCommand(CanExecute = nameof(IsNetworkMapPage))]
    private async Task CloseNetworkMapAsync()
    {
        if (!IsNetworkMapPage)
            return;
        NetworkMap.Deactivate();
        NavigateTo(pageBeforeNetworkMap);
        await ActivateCurrentPageAsync();
    }

    [RelayCommand(CanExecute = nameof(CanShowDarkWeb))]
    private async Task ShowDarkWebAsync()
    {
        if (!CanShow(EnhancedPage.DarkWeb))
            return;

        NavigateTo(EnhancedPage.DarkWeb);
        await DarkWeb.ActivateAsync();
    }

    private bool CanShowDarkWeb() => CanShow(EnhancedPage.DarkWeb);

    [RelayCommand(CanExecute = nameof(CanShowBotnet))]
    private async Task ShowBotnetAsync()
    {
        if (!CanShow(EnhancedPage.Botnet))
            return;

        NavigateTo(EnhancedPage.Botnet);
        await Botnet.ActivateAsync();
    }

    private bool CanShowBotnet() => CanShow(EnhancedPage.Botnet);

    [RelayCommand(CanExecute = nameof(CanShowCloudServers))]
    private void ShowCloudServers()
    {
        if (!CanShow(EnhancedPage.CloudServers))
            return;

        NavigateTo(EnhancedPage.CloudServers);
    }

    private bool CanShowCloudServers() => CanShow(EnhancedPage.CloudServers);

    [RelayCommand(CanExecute = nameof(CanShowWork))]
    private async Task ShowWorkAsync()
    {
        if (!CanShow(EnhancedPage.Work))
            return;

        NavigateTo(EnhancedPage.Work);
        await Work.ActivateAsync();
    }

    private bool CanShowWork() => CanShow(EnhancedPage.Work);

    [RelayCommand(CanExecute = nameof(CanShowStudy))]
    private async Task ShowStudyAsync()
    {
        if (!CanShow(EnhancedPage.Study))
            return;

        NavigateTo(EnhancedPage.Study);
        await Study.ActivateAsync();
    }

    private bool CanShowStudy() => CanShow(EnhancedPage.Study);

    [RelayCommand(CanExecute = nameof(CanShowTraining))]
    private async Task ShowTrainingAsync()
    {
        if (!CanShow(EnhancedPage.Training))
            return;

        NavigateTo(EnhancedPage.Training);
        await Training.ActivateAsync();
    }

    private bool CanShowTraining() => CanShow(EnhancedPage.Training);

    [RelayCommand(CanExecute = nameof(CanShowCrime))]
    private async Task ShowCrimeAsync()
    {
        if (!CanShow(EnhancedPage.Crime))
            return;

        NavigateTo(EnhancedPage.Crime);
        await Crime.ActivateAsync();
    }

    private bool CanShowCrime() => CanShow(EnhancedPage.Crime);

    [RelayCommand(CanExecute = nameof(CanShowFactions))]
    private async Task ShowFactionsAsync()
    {
        if (!CanShow(EnhancedPage.Factions))
            return;

        NavigateTo(EnhancedPage.Factions);
        await Factions.ActivateAsync();
    }

    private bool CanShowFactions() => CanShow(EnhancedPage.Factions);

    [RelayCommand(CanExecute = nameof(CanShowAugmentations))]
    private async Task ShowAugmentationsAsync()
    {
        if (!CanShow(EnhancedPage.Augmentations))
            return;

        NavigateTo(EnhancedPage.Augmentations);
        await Augmentations.ActivateAsync();
    }

    private bool CanShowAugmentations() => CanShow(EnhancedPage.Augmentations);

    public async Task<bool> ShowFactionChannelAsync(string? factionId)
    {
        if (!CanShow(EnhancedPage.Factions))
            return false;

        NavigateTo(EnhancedPage.Factions);
        Factions.SelectChannelOnActivation(factionId);
        await Factions.ActivateAsync();
        return true;
    }

    private Task<bool> JoinFactionFromAugmentationsAsync(string? factionId) =>
        ShowFactionChannelAsync(factionId);

    private async Task<bool> OpenBrokerAsync(string factionId)
    {
        if (!CanShow(EnhancedPage.Augmentations))
            return false;

        NavigateTo(EnhancedPage.Augmentations);
        Augmentations.SelectSellerOnActivation(factionId);
        await Augmentations.ActivateAsync();
        return true;
    }

    public async Task<bool> ShowTrainingForSkillAsync(string skillId)
    {
        if (!CanShow(EnhancedPage.Training) || string.IsNullOrWhiteSpace(skillId))
            return false;

        NavigateTo(EnhancedPage.Training);
        Training.SelectSkillOnActivation(skillId);
        await Training.ActivateAsync();
        return true;
    }

    public async Task<bool> ShowStudyForSkillAsync(string skillId)
    {
        if (!CanShow(EnhancedPage.Study) || string.IsNullOrWhiteSpace(skillId))
            return false;

        NavigateTo(EnhancedPage.Study);
        await Study.ActivateAsync();
        return true;
    }

    [RelayCommand(CanExecute = nameof(CanShowSettings))]
    private void ShowSettings()
    {
        if (!CanShow(EnhancedPage.Settings))
            return;

        NavigateTo(EnhancedPage.Settings);
    }

    private bool CanShowSettings() => CanShow(EnhancedPage.Settings);

    [RelayCommand(CanExecute = nameof(CanOpenEditor))]
    private async Task OpenEditorAsync()
    {
        if (!CanOpenEditor)
            return;

        if (!IsEditorActive)
        {
            IsEditorActive = true;
            ShowNetworkMapCommand.NotifyCanExecuteChanged();
            Editor.ClearTransientStateOnEnter();
        }

        await Editor.ActivateAsync();
    }

    public async Task OpenEditorPathAsync(string path)
    {
        if (!CanOpenEditor)
            return;
        IsEditorActive = true;
        Editor.ClearTransientStateOnEnter();
        await Editor.ActivateAsync();
        await Editor.OpenPathFromTerminalAsync(path, createIfMissing: true);
    }

    public Task WarmUpLanguageAsync(CancellationToken cancellationToken = default) =>
        Editor.WarmUpLanguageAsync(cancellationToken);

    public Task<bool> ConfirmShutdownAsync() => Editor.ConfirmCloseForShutdownAsync();

    private void CloseEditor()
    {
        IsEditorActive = false;
        ShowNetworkMapCommand.NotifyCanExecuteChanged();
    }

    private void OpenSettingsFromEditor()
    {
        IsEditorActive = false;
        NavigateTo(EnhancedPage.Settings);
    }

    private void OnGameStarted()
    {
        dispatcher.Post(() =>
        {
            if (disposed)
                return;
            IsEditorActive = false;
            if (IsNetworkMapPage)
            {
                NetworkMap.Deactivate();
                NavigateTo(EnhancedPage.Workspace);
            }
            NavigateTo(EnhancedPage.Workspace);
            Workspace.IsTerminalTabActive = true;
            ShowNetworkMapCommand.NotifyCanExecuteChanged();
        });
    }

    private void OnInterfaceChanged()
    {
        if (interfaces.EffectiveInterface != InterfaceKind.Enhanced && IsEditorActive)
        {
            IsEditorActive = false;
            ShowNetworkMapCommand.NotifyCanExecuteChanged();
        }
        if (interfaces.EffectiveInterface != InterfaceKind.Enhanced && IsSystemPage)
        {
            System.Deactivate();
            NavigateTo(EnhancedPage.Workspace);
        }
        if (interfaces.EffectiveInterface != InterfaceKind.Enhanced && IsNetworkMapPage)
        {
            NetworkMap.Deactivate();
            NavigateTo(EnhancedPage.Workspace);
        }
        OnPropertyChanged(nameof(CanOpenEditor));
        OpenEditorCommand.NotifyCanExecuteChanged();
        ShowNetworkMapCommand.NotifyCanExecuteChanged();
    }

    private void ApplyUnlocks(string[] value)
    {
        if (value is null || value.SequenceEqual(unlocked, StringComparer.Ordinal))
            return;

        unlocked = value;
        OnPropertyChanged(nameof(IsWorkVisible));
        OnPropertyChanged(nameof(IsStudyVisible));
        OnPropertyChanged(nameof(IsTrainingVisible));
        OnPropertyChanged(nameof(IsCrimeVisible));
        OnPropertyChanged(nameof(IsFactionsVisible));
        OnPropertyChanged(nameof(IsAugmentationsVisible));
        OnPropertyChanged(nameof(IsNetworkMapVisible));
        OnPropertyChanged(nameof(IsActivitiesGroupVisible));
        OnPropertyChanged(nameof(IsProgressionGroupVisible));
        NotifyNavigationCommands();
        if (!IsPageUnlocked(SelectedPage))
            NavigateTo(EnhancedPage.Workspace);
    }

    private bool IsPageUnlocked(EnhancedPage page) => page switch
    {
        EnhancedPage.Work => HasUnlock(UnlockIds.ActivitiesWork),
        EnhancedPage.Study or EnhancedPage.Training => HasUnlock(UnlockIds.ActivitiesLearn),
        EnhancedPage.Crime => HasUnlock(UnlockIds.ActivitiesCrime),
        EnhancedPage.Factions => HasUnlock(UnlockIds.FactionsInspect),
        EnhancedPage.Augmentations => HasUnlock(UnlockIds.AugmentationsInspect),
        EnhancedPage.NetworkMap => HasUnlock(UnlockIds.NetworkMapTool),
        _ => true
    };

    private bool HasUnlock(string unlockId) => unlocked.Contains(unlockId, StringComparer.Ordinal);

    private static EnhancedPage? PageFor(ActivityTarget? target) => target switch
    {
        ActivityTarget.CompanyWork => EnhancedPage.Work,
        ActivityTarget.Study => EnhancedPage.Study,
        ActivityTarget.Training => EnhancedPage.Training,
        ActivityTarget.Crime => EnhancedPage.Crime,
        ActivityTarget.FactionWork => EnhancedPage.Factions,
        _ => null
    };

    private bool CanShow(EnhancedPage page) =>
        IsPageUnlocked(page) &&
        (!activity.IsBlocking || page == EnhancedPage.Workspace || page == PageFor(activity.Target));

    private void NavigateTo(EnhancedPage page)
    {
        if (!CanShow(page))
            page = EnhancedPage.Workspace;
        if (SelectedPage == page)
            return;

        switch (SelectedPage)
        {
            case EnhancedPage.Botnet:
                Botnet.Deactivate();
                break;
            case EnhancedPage.Work:
                Work.Deactivate();
                break;
            case EnhancedPage.Study:
                Study.Deactivate();
                break;
            case EnhancedPage.Training:
                Training.Deactivate();
                break;
            case EnhancedPage.Crime:
                Crime.Deactivate();
                break;
            case EnhancedPage.Factions:
                Factions.Deactivate();
                break;
            case EnhancedPage.Augmentations:
                Augmentations.Deactivate();
                break;
            case EnhancedPage.System:
                System.Deactivate();
                break;
            case EnhancedPage.NetworkMap:
                NetworkMap.Deactivate();
                break;
            case EnhancedPage.DarkWeb:
                DarkWeb.Deactivate();
                break;
        }

        SelectedPage = page;
    }

    private async Task ActivateCurrentPageAsync()
    {
        switch (SelectedPage)
        {
            case EnhancedPage.Botnet:
                await Botnet.ActivateAsync();
                break;
            case EnhancedPage.Work:
                await Work.ActivateAsync();
                break;
            case EnhancedPage.Study:
                await Study.ActivateAsync();
                break;
            case EnhancedPage.Training:
                await Training.ActivateAsync();
                break;
            case EnhancedPage.Crime:
                await Crime.ActivateAsync();
                break;
            case EnhancedPage.Factions:
                await Factions.ActivateAsync();
                break;
            case EnhancedPage.Augmentations:
                await Augmentations.ActivateAsync();
                break;
            case EnhancedPage.DarkWeb:
                await DarkWeb.ActivateAsync();
                break;
        }
    }

    private void NotifyNavigationCommands()
    {
        ShowSystemCommand.NotifyCanExecuteChanged();
        ShowNetworkMapCommand.NotifyCanExecuteChanged();
        ShowDarkWebCommand.NotifyCanExecuteChanged();
        ShowBotnetCommand.NotifyCanExecuteChanged();
        ShowCloudServersCommand.NotifyCanExecuteChanged();
        ShowWorkCommand.NotifyCanExecuteChanged();
        ShowStudyCommand.NotifyCanExecuteChanged();
        ShowTrainingCommand.NotifyCanExecuteChanged();
        ShowCrimeCommand.NotifyCanExecuteChanged();
        ShowFactionsCommand.NotifyCanExecuteChanged();
        ShowAugmentationsCommand.NotifyCanExecuteChanged();
        ShowSettingsCommand.NotifyCanExecuteChanged();
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(ActivityPresenter.IsBlocking) or nameof(ActivityPresenter.Target)))
            return;

        Editor.SetBlocked(activity.IsBlocking);
        if (activity.IsBlocking)
        {
            Botnet.Deactivate();
            System.Deactivate();
            if (IsNetworkMapPage)
            {
                NetworkMap.Deactivate();
                NavigateTo(EnhancedPage.Workspace);
            }
            IsEditorActive = false;
            if (SelectedPage != EnhancedPage.Workspace && SelectedPage != PageFor(activity.Target))
                NavigateTo(EnhancedPage.Workspace);
            ShowNetworkMapCommand.NotifyCanExecuteChanged();
            OpenEditorCommand.NotifyCanExecuteChanged();
        }

        OnPropertyChanged(nameof(CanOpenEditor));
        NotifyNavigationCommands();
        OpenEditorCommand.NotifyCanExecuteChanged();
        ShowNetworkMapCommand.NotifyCanExecuteChanged();
    }
}
