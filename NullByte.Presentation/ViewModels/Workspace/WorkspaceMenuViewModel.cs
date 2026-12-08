using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullByte.Navigation;
using NullByte.ViewModels.Settings;
using NullByte.ViewModels.Startup;

namespace NullByte.ViewModels.Workspace;

public partial class WorkspaceMenuViewModel : ObservableObject
{
    private readonly INavigationService navigation;

    public WorkspaceMenuViewModel(INavigationService navigation) => this.navigation = navigation;

    public event Action? SpikeViewRequested;

    [RelayCommand]
    private void ShowWorkspace() => navigation.NavigateTo<WorkspaceViewModel>();

    [RelayCommand]
    private void ShowSpikeView() => SpikeViewRequested?.Invoke();

    [RelayCommand]
    private void ShowSettings() => navigation.NavigateTo<SettingsViewModel>();

    [RelayCommand]
    private void ReplayStartup() => navigation.NavigateTo<StartupViewModel>();
}
