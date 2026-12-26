using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Activities;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Persistence;
using NullByte.Presentation.Settings;
using System.ComponentModel;

namespace NullByte.Presentation.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
    private readonly ActivityPresenter activity;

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
        Stats = new EnhancedStatsViewModel(game, activity, dispatcher, saves);
        Settings = new EnhancedSettingsViewModel(interfaces, settings, newGames, game, dispatcher);
        activity.PropertyChanged += OnActivityPropertyChanged;
    }

    public EnhancedWorkspaceViewModel Workspace { get; }

    public EnhancedStatsViewModel Stats { get; }

    public EnhancedSettingsViewModel Settings { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWorkspacePage))]
    [NotifyPropertyChangedFor(nameof(IsSettingsPage))]
    public partial EnhancedPage SelectedPage { get; set; } = EnhancedPage.Workspace;

    public bool IsWorkspacePage => SelectedPage == EnhancedPage.Workspace;

    public bool IsSettingsPage => SelectedPage == EnhancedPage.Settings;

    public bool CanOpenSettings => !activity.IsBlocking;

    public void Dispose()
    {
        activity.PropertyChanged -= OnActivityPropertyChanged;
        Workspace.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => SelectedPage = EnhancedPage.Workspace;

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private void ShowSettings() => SelectedPage = EnhancedPage.Settings;

    private void OnActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ActivityPresenter.IsBlocking))
            return;
        if (activity.IsBlocking && SelectedPage == EnhancedPage.Settings)
            SelectedPage = EnhancedPage.Workspace;
        OnPropertyChanged(nameof(CanOpenSettings));
        ShowSettingsCommand.NotifyCanExecuteChanged();
    }
}
