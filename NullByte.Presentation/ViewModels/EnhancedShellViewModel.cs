using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Projection;
using NullByte.Presentation.Settings;
using System.ComponentModel;

namespace NullByte.Presentation.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Botnet,
    CloudServers,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
    private readonly ActivityPresenter activity;
    private readonly ViewProjection elapsedProjection;

    public EnhancedShellViewModel(
        IGame game,
        TerminalViewModel terminal,
        ActivityPresenter activity,
        IInterfaceSelection interfaces,
        ISaveGameService? saves,
        IDispatcher dispatcher,
        ISettingsService? settings = null,
        INewGameService? newGames = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(activity);
        ArgumentNullException.ThrowIfNull(interfaces);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.activity = activity;
        Workspace = new EnhancedWorkspaceViewModel(game, terminal, activity, dispatcher);
        Botnet = new BotnetViewModel(game, dispatcher);
        Cloud = new CloudServersViewModel(game, dispatcher);
        Stats = new EnhancedStatsViewModel(game, activity, dispatcher, saves);
        Settings = new EnhancedSettingsViewModel(interfaces, settings, newGames, game, dispatcher);
        elapsedProjection = ViewProjection.Bind(
            game,
            dispatcher,
            _ => game.Clock.Elapsed,
            elapsed => ElapsedTimeDisplay = ActivityDisplay.Elapsed(elapsed));
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public EnhancedWorkspaceViewModel Workspace { get; }

    public BotnetViewModel Botnet { get; }

    public CloudServersViewModel Cloud { get; }

    public EnhancedStatsViewModel Stats { get; }

    public EnhancedSettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkspacePage))]
    [NotifyPropertyChangedFor(nameof(IsBotnetPage))]
    [NotifyPropertyChangedFor(nameof(IsCloudServersPage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    public partial EnhancedPage SelectedPage { get; set; } = EnhancedPage.Workspace;

    public bool IsWorkspacePage => SelectedPage == EnhancedPage.Workspace;

    public bool IsBotnetPage => SelectedPage == EnhancedPage.Botnet;

    public bool IsCloudServersPage => SelectedPage == EnhancedPage.CloudServers;

    public bool IsSettingsPage => SelectedPage == EnhancedPage.Settings;

    public bool CanNavigate => !activity.IsBlocking;

    [ObservableProperty]
    public partial string ElapsedTimeDisplay { get; set; } = "00:00";

    public void Dispose()
    {
        elapsedProjection.Dispose();
        activity.PropertyChanged -= OnActivityPropertyChanged;
        Workspace.Dispose();
        Botnet.Dispose();
        Cloud.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => NavigateTo(EnhancedPage.Workspace);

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

        if (activity.IsBlocking)
        {
            Botnet.Deactivate();
            SelectedPage = EnhancedPage.Workspace;
        }

        OnPropertyChanged(nameof(CanNavigate));
        ShowBotnetCommand.NotifyCanExecuteChanged();
        ShowCloudServersCommand.NotifyCanExecuteChanged();
        ShowSettingsCommand.NotifyCanExecuteChanged();
    }
}
