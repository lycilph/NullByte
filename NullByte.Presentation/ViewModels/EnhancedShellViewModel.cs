using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Core.Contracts;
using NullByte.Presentation.Interface;
using NullByte.Presentation.Infrastructure;
using NullByte.Presentation.Persistence;

namespace NullByte.Presentation.ViewModels;

public enum EnhancedPage
{
    Workspace,
    Settings
}

public sealed partial class EnhancedShellViewModel : ObservableObject, IDisposable
{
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

        Workspace = new EnhancedWorkspaceViewModel(game, terminal, focusedActivity, dispatcher);
        Stats = new EnhancedStatsViewModel(game, dispatcher, saves);
        Settings = new EnhancedSettingsViewModel(interfaces);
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

    public void Dispose()
    {
        Workspace.Dispose();
        Stats.Dispose();
        Settings.Dispose();
    }

    [RelayCommand]
    private void ShowWorkspace() => SelectedPage = EnhancedPage.Workspace;

    [RelayCommand]
    private void ShowSettings() => SelectedPage = EnhancedPage.Settings;
}
