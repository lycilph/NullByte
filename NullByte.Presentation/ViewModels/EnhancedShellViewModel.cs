using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;
using System.ComponentModel;

namespace NullByte.Presentation.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
    private readonly FocusedActivityViewModel focusedActivity;

    public EnhancedShellViewModel(
        IGame game,
        TerminalViewModel terminal,
        FocusedActivityViewModel focusedActivity,
        IInterfaceSelection interfaces,
        ISaveGameService? saves,
        IDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(focusedActivity);
        ArgumentNullException.ThrowIfNull(interfaces);
        ArgumentNullException.ThrowIfNull(dispatcher);

        this.focusedActivity = focusedActivity;
        Workspace = new EnhancedWorkspaceViewModel(game, terminal, focusedActivity, dispatcher);
        Stats = new EnhancedStatsViewModel(game, dispatcher, saves);
        Settings = new EnhancedSettingsViewModel(interfaces);
        focusedActivity.PropertyChanged += OnFocusedActivityPropertyChanged;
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

    public bool CanOpenSettings => !focusedActivity.IsBlocking;

    public void Dispose()
    {
        focusedActivity.PropertyChanged -= OnFocusedActivityPropertyChanged;
        Workspace.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => SelectedPage = EnhancedPage.Workspace;

    [RelayCommand(CanExecute = nameof(CanOpenSettings))]
    private void ShowSettings() => SelectedPage = EnhancedPage.Settings;

    private void OnFocusedActivityPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(FocusedActivityViewModel.IsBlocking))
            return;
        if (focusedActivity.IsBlocking && SelectedPage == EnhancedPage.Settings)
            SelectedPage = EnhancedPage.Workspace;
        OnPropertyChanged(nameof(CanOpenSettings));
        ShowSettingsCommand.NotifyCanExecuteChanged();
    }
}
