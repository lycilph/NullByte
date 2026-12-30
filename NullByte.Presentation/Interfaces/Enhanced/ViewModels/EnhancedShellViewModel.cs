using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using System.ComponentModel;
using NullByte.Presentation.Application.Interface;
using NullByte.Presentation.Interfaces.Enhanced.Editor;
using NullByte.Presentation.Shared.Activities;
using NullByte.Presentation.Shared.Dialogs;
using NullByte.Presentation.Shared.Infrastructure;
using NullByte.Presentation.Shared.ViewModels;

namespace NullByte.Presentation.Interfaces.Enhanced.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Botnet,
    CloudServers,
    System,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
    private readonly IDispatcher dispatcher;
    private readonly ActivityPresenter activity;
    private readonly IInterfaceSelection interfaces;
    private readonly INewGameService? newGames;
    private readonly ViewProjection elapsedProjection;
    private bool disposed;

    public EnhancedShellViewModel(
        IGame game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        IInterfaceSelection interfaces,
        ISaveGameService? saves,
        IDispatcher dispatcher,
        ISettingsService? settings = null,
        INewGameService? newGames = null,
        IEditorScriptService? editorScripts = null,
        IDialogService? dialogService = null)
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
        Stats = new EnhancedStatsViewModel(game, activity, dispatcher, saves);
        System = new SystemChannelViewModel(game, dispatcher);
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
            _ => game.Clock.Elapsed,
            elapsed => ElapsedTimeDisplay = ActivityDisplay.Elapsed(elapsed));
        activity.PropertyChanged += OnActivityPropertyChanged;
        interfaces.Changed += OnInterfaceChanged;
        if (newGames is not null)
            newGames.GameStarted += OnGameStarted;
    }

    public EnhancedWorkspaceViewModel Workspace { get; }

    public BotnetViewModel Botnet { get; }

    public CloudServersViewModel Cloud { get; }

    public EnhancedStatsViewModel Stats { get; }

    public EnhancedSettingsViewModel Settings { get; }

    public EditorWorkspaceViewModel Editor { get; }

    public SystemChannelViewModel System { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsShellContentVisible))]
    [NotifyPropertyChangedFor(nameof(CanOpenEditor))]
    public partial bool IsEditorActive { get; private set; }

    public bool IsShellContentVisible => !IsEditorActive && !IsSystemPage;

    public bool CanOpenEditor => !activity.IsBlocking && interfaces.EffectiveInterface == InterfaceKind.Enhanced;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkspacePage))]
    [NotifyPropertyChangedFor(nameof(IsBotnetPage))]
    [NotifyPropertyChangedFor(nameof(IsCloudServersPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    [NotifyPropertyChangedFor(nameof(IsSystemPage))]
    [NotifyPropertyChangedFor(nameof(IsShellContentVisible))]
    public partial EnhancedPage SelectedPage { get; set; } = EnhancedPage.Workspace;

    public bool IsWorkspacePage => SelectedPage == EnhancedPage.Workspace;

    public bool IsBotnetPage => SelectedPage == EnhancedPage.Botnet;

    public bool IsCloudServersPage => SelectedPage == EnhancedPage.CloudServers;

    public bool IsSettingsPage => SelectedPage == EnhancedPage.Settings;

    public bool IsSystemPage => SelectedPage == EnhancedPage.System;

    private EnhancedPage pageBeforeSystem = EnhancedPage.Workspace;

    partial void OnSelectedPageChanged(EnhancedPage value) => CloseSystemCommand.NotifyCanExecuteChanged();

    public bool CanNavigate => !activity.IsBlocking;

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00";

    public void Dispose()
    {
        disposed = true;
        if (newGames is not null)
            newGames.GameStarted -= OnGameStarted;
        elapsedProjection.Dispose();
        activity.PropertyChanged -= OnActivityPropertyChanged;
        interfaces.Changed -= OnInterfaceChanged;
        Editor.Dispose();
        System.Dispose();
        Workspace.Dispose();
        Botnet.Dispose();
        Cloud.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => NavigateTo(EnhancedPage.Workspace);

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private async Task ShowSystemAsync()
    {
        if (!CanNavigate || IsSystemPage || IsEditorActive)
            return;
        pageBeforeSystem = SelectedPage;
        NavigateTo(EnhancedPage.System);
        await System.ActivateAsync();
    }

    [RelayCommand(CanExecute = nameof(IsSystemPage))]
    private async Task CloseSystemAsync()
    {
        if (!IsSystemPage)
            return;
        System.Deactivate();
        NavigateTo(pageBeforeSystem);
        if (SelectedPage == EnhancedPage.Botnet)
            await Botnet.ActivateAsync();
    }

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private async Task ShowBotnetAsync()
    {
        if (!CanNavigate)
            return;

        NavigateTo(EnhancedPage.Botnet);
        await Botnet.ActivateAsync();
    }

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private void ShowCloudServers()
    {
        if (!CanNavigate)
            return;

        NavigateTo(EnhancedPage.CloudServers);
    }

    [RelayCommand(CanExecute = nameof(CanNavigate))]
    private void ShowSettings()
    {
        if (!CanNavigate)
            return;

        NavigateTo(EnhancedPage.Settings);
    }

    [RelayCommand(CanExecute = nameof(CanOpenEditor))]
    private async Task OpenEditorAsync()
    {
        if (!CanOpenEditor)
            return;

        if (!IsEditorActive)
        {
            IsEditorActive = true;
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

    private void CloseEditor() => IsEditorActive = false;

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
            NavigateTo(EnhancedPage.Workspace);
            Workspace.IsTerminalTabActive = true;
        });
    }

    private void OnInterfaceChanged()
    {
        if (interfaces.EffectiveInterface != InterfaceKind.Enhanced && IsEditorActive)
            IsEditorActive = false;
        if (interfaces.EffectiveInterface != InterfaceKind.Enhanced && IsSystemPage)
        {
            System.Deactivate();
            NavigateTo(EnhancedPage.Workspace);
        }
        OnPropertyChanged(nameof(CanOpenEditor));
        OpenEditorCommand.NotifyCanExecuteChanged();
    }

    private void NavigateTo(EnhancedPage page)
    {
        if (SelectedPage == EnhancedPage.Botnet && page != EnhancedPage.Botnet)
            Botnet.Deactivate();
        SelectedPage = page;
    }

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ActivityPresenter.IsBlocking))
            return;

        Editor.SetBlocked(activity.IsBlocking);
        if (activity.IsBlocking)
        {
            Botnet.Deactivate();
            System.Deactivate();
            IsEditorActive = false;
            SelectedPage = EnhancedPage.Workspace;
        }

        OnPropertyChanged(nameof(CanNavigate));
        OnPropertyChanged(nameof(CanOpenEditor));
        ShowBotnetCommand.NotifyCanExecuteChanged();
        ShowCloudServersCommand.NotifyCanExecuteChanged();
        ShowSettingsCommand.NotifyCanExecuteChanged();
        ShowSystemCommand.NotifyCanExecuteChanged();
        OpenEditorCommand.NotifyCanExecuteChanged();
    }
}
